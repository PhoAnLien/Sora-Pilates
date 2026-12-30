using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Google.Cloud.Firestore;
using PilatesStudio.Infrastructure.Services;

namespace PilatesStudio.Infrastructure.Persistence;

/// <summary>
/// Hợp đồng đẩy thay đổi từ InMemoryStudioStore xuống kho lưu trữ bền vững (Write-Through).
/// </summary>
public interface IStudioPersistenceNotifier
{
    void EnqueueCollectionsSync(InMemoryStudioStore store, IEnumerable<string> collectionNames);
    void EnqueueDocumentDelete(string collectionName, string documentId);
}

/// <summary>
/// Dịch vụ kết nối & đồng bộ hai chiều thời gian thực (nạp theo lô tối ưu gRPC + lắng nghe Realtime Snapshot + ghi tức thời)
/// với Google Cloud Firestore (sora-pilates-1d050 / database: sorapilates).
/// Đảm bảo sửa dữ liệu ở Local hay trên Deploy (Render) đều tự động đồng bộ sang nhau mà không cần khởi động lại server.
/// </summary>
public sealed class FirestoreSyncService : IStudioPersistenceNotifier
{
    private const string ProjectId = "sora-pilates-1d050";
    private const string DatabaseId = "sorapilates";
    private const int MaxConcurrentReads = 6;

    // Các bảng danh mục cần đối soát xóa sạch bản ghi cũ trên Firestore nếu đã bị xóa trong Store
    private static readonly HashSet<string> ExactMirrorCollections = new(StringComparer.OrdinalIgnoreCase)
    {
        "packageDefinitions",
        "rooms",
        "instructors",
        "vouchers",
        "studioPromotions",
        "faceIdDevices",
        "faceIdProfiles"
    };

    private static readonly JsonSerializerOptions ResilientJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly FirestoreDb? _db;
    private readonly Channel<PersistenceWorkItem> _writeChannel = Channel.CreateUnbounded<PersistenceWorkItem>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
    private readonly List<FirestoreChangeListener> _listeners = new();
    private readonly object _listenerLock = new();
    private Timer? _periodicRefreshTimer;
    private int _pendingWrites;
    private bool _realtimeStarted;
    private volatile bool _quotaExhausted;

    public bool IsConnected => _db is not null;
    public bool IsInitialSyncCompleted { get; private set; }
    public string? LastSyncError { get; private set; }
    public DateTimeOffset? LastInitialSyncUtc { get; private set; }
    public string? CredentialSource { get; private set; }
    public event Action? OnSyncStateChanged;
    public int ActiveListenerCount
    {
        get { lock (_listenerLock) return _listeners.Count; }
    }

    private sealed record PersistenceWorkItem(
        bool IsDelete,
        string CollectionName,
        string? DocumentId,
        List<(string Id, Dictionary<string, object?> Data)>? Upserts);

    public FirestoreSyncService(string? credentialsPath = null)
    {
        try
        {
            Environment.SetEnvironmentVariable("FIRESTORE_EMULATOR_HOST", null);
            Environment.SetEnvironmentVariable("HTTP_PROXY", null);
            Environment.SetEnvironmentVariable("HTTPS_PROXY", null);
            System.Net.Http.HttpClient.DefaultProxy = new System.Net.WebProxy();

            var rawJson = ResolveInlineCredentialsJson();
            if (!string.IsNullOrWhiteSpace(rawJson))
            {
#pragma warning disable CS0618
                _db = new FirestoreDbBuilder
                {
                    ProjectId = ProjectId,
                    DatabaseId = DatabaseId,
                    JsonCredentials = rawJson,
                    EmulatorDetection = Google.Api.Gax.EmulatorDetection.None
                }.Build();
#pragma warning restore CS0618
                CredentialSource = "InlineJsonEnv";
                _ = Task.Run(ProcessWriteQueueAsync);
                return;
            }

            var resolvedPath = ResolveCredentialsPath(credentialsPath);
            if (!string.IsNullOrWhiteSpace(resolvedPath) && File.Exists(resolvedPath))
            {
                Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", resolvedPath);
                _db = new FirestoreDbBuilder
                {
                    ProjectId = ProjectId,
                    DatabaseId = DatabaseId,
                    EmulatorDetection = Google.Api.Gax.EmulatorDetection.None
                }.Build();
                CredentialSource = resolvedPath;
                _ = Task.Run(ProcessWriteQueueAsync);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Firestore] Lỗi khởi tạo: {ex.Message}");
            LastSyncError = ex.Message;
            _db = null;
        }
    }

    public async Task SyncInitialDataAsync(InMemoryStudioStore store)
    {
        if (_db is null) return;

        store.SetPersistenceSuppressed(true);
        try
        {
            LastSyncError = null;
            _quotaExhausted = false;

            // Bước 1: Thử nạp bảng users trước để mở kết nối gRPC & phát hiện sớm nếu Firestore hết Quota (tránh chờ 30+ bảng lỗi liên tiếp)
            await LoadCollectionAsync("users", store.UserAccounts, store.SyncLock);
            if (!string.IsNullOrWhiteSpace(LastSyncError) && LastSyncError.Contains("ResourceExhausted", StringComparison.OrdinalIgnoreCase))
            {
                _quotaExhausted = true;
                Console.WriteLine("[Firestore] Đã chạm giới hạn hạn mức đọc miễn phí (Quota exceeded) trong ngày — tạm dừng tải các bảng còn lại.");
                return;
            }

            // Bước 2: Chỉ nạp các bảng nghiệp vụ đang hoạt động (bỏ các bảng cũ không còn dùng để tiết kiệm lượt đọc Firestore)
            var loaders = new Func<Task>[]
            {
                () => LoadCollectionAsync("packageDefinitions", store.PackageDefinitions, store.SyncLock),
                () => LoadCollectionAsync("branches", store.Branches, store.SyncLock),
                () => LoadCollectionAsync("rooms", store.Rooms, store.SyncLock),
                () => LoadCollectionAsync("instructors", store.Instructors, store.SyncLock),
                () => LoadCollectionAsync("members", store.Members, store.SyncLock),
                () => LoadCollectionAsync("memberPackages", store.MemberPackages, store.SyncLock),
                () => LoadCollectionAsync("classSessions", store.Sessions, store.SyncLock),
                () => LoadCollectionAsync("bookings", store.Bookings, store.SyncLock),
                () => LoadCollectionAsync("vouchers", store.Vouchers, store.SyncLock),
                () => LoadCollectionAsync("studioPromotions", store.StudioPromotions, store.SyncLock),
                () => LoadCollectionAsync("voucherRedemptions", store.VoucherRedemptions, store.SyncLock),
                () => LoadCollectionAsync("registrationOrders", store.RegistrationOrders, store.SyncLock),
                () => LoadCollectionAsync("newsArticles", store.NewsArticles, store.SyncLock),
                () => LoadCollectionAsync("sessionLedger", store.SessionLedger, store.SyncLock, maxDocs: 500),
                () => LoadCollectionAsync("leads", store.Leads, store.SyncLock),
                () => LoadCollectionAsync("waitlistEntries", store.Waitlist, store.SyncLock),
                () => LoadCollectionAsync("classRatings", store.ClassRatings, store.SyncLock),
                () => LoadCollectionAsync("ratingFollowUps", store.RatingFollowUps, store.SyncLock),
                () => LoadCollectionAsync("notificationTemplates", store.NotificationTemplates, store.SyncLock),
                () => LoadCollectionAsync("notificationLogs", store.NotificationLogs, store.SyncLock, maxDocs: 300),
                () => LoadCollectionAsync("auditLogs", store.AuditLogs, store.SyncLock, maxDocs: 400),
                () => LoadCollectionAsync("staffAlerts", store.StaffAlerts, store.SyncLock),
                () => LoadCollectionAsync("faceIdDevices", store.FaceIdDevices, store.SyncLock),
                () => LoadCollectionAsync("faceIdProfiles", store.MemberFaceProfiles, store.SyncLock),
                () => LoadCollectionAsync("faceIdLogs", store.FaceIdCheckInLogs, store.SyncLock, maxDocs: 300)
            };

            using var throttler = new SemaphoreSlim(MaxConcurrentReads, MaxConcurrentReads);
            var tasks = loaders.Select(async loader =>
            {
                await throttler.WaitAsync();
                try
                {
                    await loader();
                }
                finally
                {
                    throttler.Release();
                }
            });

            await Task.WhenAll(tasks);
            IsInitialSyncCompleted = true;
            LastInitialSyncUtc = DateTimeOffset.UtcNow;
        }
        catch (Exception ex)
        {
            LastSyncError = ex.Message;
            Console.WriteLine($"[Firestore] Lỗi đồng bộ tổng: {ex.Message}");
        }
        finally
        {
            store.SetPersistenceSuppressed(false);
            try { OnSyncStateChanged?.Invoke(); } catch { }
            store.NotifyStoreChanged();
        }
    }

    /// <summary>
    /// Lắng nghe Realtime cho 12 bảng nghiệp vụ cốt lõi (gói tập, tài khoản, học viên, lịch lớp, booking, voucher, tin tức, Face ID)
    /// kết hợp vòng đồng bộ toàn phần mỗi 45 giây để Local và Render luôn hiển thị khớp 100% dữ liệu mới nhất.
    /// </summary>
    public void StartRealtimeSync(InMemoryStudioStore store)
    {
        if (_db is null || _quotaExhausted) return;

        lock (_listenerLock)
        {
            if (_realtimeStarted) return;
            _realtimeStarted = true;

            RegisterListener("packageDefinitions", store.PackageDefinitions, store);
            RegisterListener("users", store.UserAccounts, store);
            RegisterListener("members", store.Members, store);
            RegisterListener("memberPackages", store.MemberPackages, store);
            RegisterListener("classSessions", store.Sessions, store);
            RegisterListener("bookings", store.Bookings, store);
            RegisterListener("vouchers", store.Vouchers, store);
            RegisterListener("studioPromotions", store.StudioPromotions, store);
            RegisterListener("newsArticles", store.NewsArticles, store);
            RegisterListener("instructors", store.Instructors, store);
            RegisterListener("rooms", store.Rooms, store);
            RegisterListener("faceIdDevices", store.FaceIdDevices, store);
            RegisterListener("faceIdProfiles", store.MemberFaceProfiles, store);

            _periodicRefreshTimer = new Timer(async _ =>
            {
                if (_quotaExhausted || Volatile.Read(ref _pendingWrites) > 0) return;
                try
                {
                    await RefreshSecondaryCollectionsAsync(store);
                }
                catch { }
            }, null, TimeSpan.FromMinutes(15), TimeSpan.FromMinutes(15));
        }
    }

    /// <summary>
    /// Chỉ làm mới định kỳ (5 phút/lần) các bảng phụ không có Realtime Listener — giảm >90% lượt đọc Firestore (DATA-002).
    /// </summary>
    private async Task RefreshSecondaryCollectionsAsync(InMemoryStudioStore store)
    {
        if (_db is null) return;
        store.SetPersistenceSuppressed(true);
        try
        {
            var loaders = new Func<Task>[]
            {
                () => LoadCollectionAsync("branches", store.Branches, store.SyncLock),
                () => LoadCollectionAsync("voucherRedemptions", store.VoucherRedemptions, store.SyncLock),
                () => LoadCollectionAsync("registrationOrders", store.RegistrationOrders, store.SyncLock),
                () => LoadCollectionAsync("sessionLedger", store.SessionLedger, store.SyncLock, maxDocs: 500),
                () => LoadCollectionAsync("leads", store.Leads, store.SyncLock),
                () => LoadCollectionAsync("waitlistEntries", store.Waitlist, store.SyncLock),
                () => LoadCollectionAsync("classRatings", store.ClassRatings, store.SyncLock),
                () => LoadCollectionAsync("ratingFollowUps", store.RatingFollowUps, store.SyncLock),
                () => LoadCollectionAsync("notificationTemplates", store.NotificationTemplates, store.SyncLock),
                () => LoadCollectionAsync("notificationLogs", store.NotificationLogs, store.SyncLock, maxDocs: 300),
                () => LoadCollectionAsync("auditLogs", store.AuditLogs, store.SyncLock, maxDocs: 400),
                () => LoadCollectionAsync("staffAlerts", store.StaffAlerts, store.SyncLock),
                () => LoadCollectionAsync("faceIdLogs", store.FaceIdCheckInLogs, store.SyncLock, maxDocs: 300)
            };

            using var throttler = new SemaphoreSlim(4, 4);
            var tasks = loaders.Select(async loader =>
            {
                await throttler.WaitAsync();
                try { await loader(); }
                finally { throttler.Release(); }
            });
            await Task.WhenAll(tasks);
            LastInitialSyncUtc = DateTimeOffset.UtcNow;
        }
        finally
        {
            store.SetPersistenceSuppressed(false);
            try { OnSyncStateChanged?.Invoke(); } catch { }
            store.NotifyStoreChanged();
        }
    }

    private void RegisterListener<T>(string collectionName, List<T> targetList, InMemoryStudioStore store)
    {
        if (_db is null) return;
        try
        {
            var listener = _db.Collection(collectionName).Listen(snapshot =>
            {
                if (Volatile.Read(ref _pendingWrites) > 0) return;

                var loaded = DeserializeSnapshot<T>(collectionName, snapshot);
                lock (store.SyncLock)
                {
                    targetList.Clear();
                    targetList.AddRange(loaded);
                }
                LastInitialSyncUtc = DateTimeOffset.UtcNow;
                store.NotifyStoreChanged();
            });
            _listeners.Add(listener);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Firestore] Không thể mở Realtime Listener cho '{collectionName}': {ex.Message}");
        }
    }

    public void EnqueueCollectionsSync(InMemoryStudioStore store, IEnumerable<string> collectionNames)
    {
        if (_db is null) return;

        var workItems = new List<PersistenceWorkItem>();
        lock (store.SyncLock)
        {
            foreach (var colName in collectionNames.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var upserts = SnapshotCollectionForWrite(store, colName);
                if (upserts is not null)
                {
                    workItems.Add(new PersistenceWorkItem(false, colName, null, upserts));
                }
            }
        }

        foreach (var item in workItems)
        {
            Interlocked.Increment(ref _pendingWrites);
            if (!_writeChannel.Writer.TryWrite(item))
            {
                Interlocked.Decrement(ref _pendingWrites);
            }
        }
    }

    public void EnqueueDocumentDelete(string collectionName, string documentId)
    {
        if (_db is null || string.IsNullOrWhiteSpace(documentId)) return;
        Interlocked.Increment(ref _pendingWrites);
        if (!_writeChannel.Writer.TryWrite(new PersistenceWorkItem(true, collectionName, documentId, null)))
        {
            Interlocked.Decrement(ref _pendingWrites);
        }
    }

    public async Task FlushPendingWritesAsync(TimeSpan timeout)
    {
        var deadline = DateTimeOffset.UtcNow.Add(timeout);
        while (Volatile.Read(ref _pendingWrites) > 0 && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(100);
        }
    }

    private async Task ProcessWriteQueueAsync()
    {
        if (_db is null) return;

        await foreach (var item in _writeChannel.Reader.ReadAllAsync())
        {
            try
            {
                await ExecuteWriteWithRetryAsync(item);
            }
            catch (Exception ex)
            {
                LastSyncError = $"[Ghi {item.CollectionName}] {ex.Message}";
                Console.WriteLine($"[Firestore] Lỗi ghi '{item.CollectionName}' sau 3 lần thử: {ex.Message}");
            }
            finally
            {
                Interlocked.Decrement(ref _pendingWrites);
            }
        }
    }

    private async Task ExecuteWriteWithRetryAsync(PersistenceWorkItem item)
    {
        if (_db is null) return;
        var delaysMs = new[] { 500, 1500, 3000 };

        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var col = _db.Collection(item.CollectionName);
                if (item.IsDelete && !string.IsNullOrWhiteSpace(item.DocumentId))
                {
                    await col.Document(item.DocumentId).DeleteAsync();
                    return;
                }

                if (item.Upserts is not null)
                {
                    var activeIds = new HashSet<string>(StringComparer.Ordinal);
                    // Gom theo lô WriteBatch nguyên tử (tối đa 400 document/batch) thay vì ghi lẻ từng bản ghi (DATA-001)
                    const int batchSize = 400;
                    for (var i = 0; i < item.Upserts.Count; i += batchSize)
                    {
                        var batch = _db.StartBatch();
                        var end = Math.Min(i + batchSize, item.Upserts.Count);
                        for (var j = i; j < end; j++)
                        {
                            var (id, dict) = item.Upserts[j];
                            activeIds.Add(id);
                            batch.Set(col.Document(id), dict, SetOptions.MergeAll);
                        }
                        await batch.CommitAsync();
                    }

                    // Đối với các bảng danh mục, tự động dọn sạch các bản ghi cũ đã bị xóa trong Store
                    if (ExactMirrorCollections.Contains(item.CollectionName))
                    {
                        var staleRefs = new List<DocumentReference>();
                        await foreach (var docRef in col.ListDocumentsAsync())
                        {
                            if (!activeIds.Contains(docRef.Id))
                                staleRefs.Add(docRef);
                        }
                        for (var i = 0; i < staleRefs.Count; i += batchSize)
                        {
                            var delBatch = _db.StartBatch();
                            var end = Math.Min(i + batchSize, staleRefs.Count);
                            for (var j = i; j < end; j++)
                                delBatch.Delete(staleRefs[j]);
                            await delBatch.CommitAsync();
                        }
                    }
                }
                return;
            }
            catch when (attempt < delaysMs.Length)
            {
                await Task.Delay(delaysMs[attempt]);
            }
        }
    }

    private static List<(string Id, Dictionary<string, object?> Data)>? SnapshotCollectionForWrite(InMemoryStudioStore store, string collectionName)
    {
        return collectionName switch
        {
            "users" => SerializeList(store.UserAccounts, x => x.Id),
            "branches" => SerializeList(store.Branches, x => x.Id),
            "rooms" => SerializeList(store.Rooms, x => x.Id),
            "instructors" => SerializeList(store.Instructors, x => x.Id),
            "members" => SerializeList(store.Members, x => x.Id),
            "leads" => SerializeList(store.Leads, x => x.Id),
            "packageDefinitions" => SerializeList(store.PackageDefinitions, x => x.Id),
            "memberPackages" => SerializeList(store.MemberPackages, x => x.Id),
            "sessionLedger" => SerializeList(store.SessionLedger, x => x.Id),
            "classSessions" => SerializeList(store.Sessions, x => x.Id),
            "bookings" => SerializeList(store.Bookings, x => x.Id),
            "waitlistEntries" => SerializeList(store.Waitlist, x => x.Id),
            "vouchers" => SerializeList(store.Vouchers, x => x.Id),
            "studioPromotions" => SerializeList(store.StudioPromotions, x => x.Id),
            "voucherRedemptions" => SerializeList(store.VoucherRedemptions, x => x.Id),
            "registrationOrders" => SerializeList(store.RegistrationOrders, x => x.Id),
            "refunds" => SerializeList(store.RefundRequests, x => x.Id),
            "cashierShiftClosures" => SerializeList(store.ShiftClosures, x => x.Id),
            "classRatings" => SerializeList(store.ClassRatings, x => x.Id),
            "ratingFollowUps" => SerializeList(store.RatingFollowUps, x => x.Id),
            "newsArticles" => SerializeList(store.NewsArticles, x => x.Id),
            "customerCohorts" => SerializeList(store.CustomerCohorts, x => x.Id),
            "timesheets" => SerializeList(store.Timesheets, x => x.Id),
            "substituteRequests" => SerializeList(store.SubstituteRequests, x => x.Id),
            "payrollPeriods" => SerializeList(store.PayrollPeriods, x => x.Id),
            "payrollLines" => SerializeList(store.PayrollAdjustments, x => x.Id),
            "notificationTemplates" => SerializeList(store.NotificationTemplates, x => x.Id),
            "notificationLogs" => SerializeList(store.NotificationLogs, x => x.Id),
            "auditLogs" => SerializeList(store.AuditLogs, x => x.Id),
            "staffAlerts" => SerializeList(store.StaffAlerts, x => x.Id),
            "faceIdDevices" => SerializeList(store.FaceIdDevices, x => x.Id),
            "faceIdProfiles" => SerializeList(store.MemberFaceProfiles, x => x.Id),
            "faceIdLogs" => SerializeList(store.FaceIdCheckInLogs, x => x.Id),
            _ => null
        };
    }

    private static List<(string Id, Dictionary<string, object?> Data)> SerializeList<T>(IEnumerable<T> items, Func<T, string> getId)
    {
        var list = new List<(string, Dictionary<string, object?>)>();
        foreach (var item in items)
        {
            var id = getId(item);
            if (string.IsNullOrWhiteSpace(id)) continue;
            var json = JsonSerializer.Serialize(item);
            using var doc = JsonDocument.Parse(json);
            if (ToClrObject(doc.RootElement) is Dictionary<string, object?> dict)
            {
                list.Add((id, dict));
            }
        }
        return list;
    }

    private async Task LoadCollectionAsync<T>(string collectionName, List<T> targetList, object syncLock, int? maxDocs = null)
    {
        if (_db is null) return;

        try
        {
            Query query = _db.Collection(collectionName);
            if (maxDocs.HasValue && maxDocs.Value > 0)
            {
                query = query.Limit(maxDocs.Value);
            }
            var snapshot = await query.GetSnapshotAsync();
            var loaded = DeserializeSnapshot<T>(collectionName, snapshot);

            lock (syncLock)
            {
                targetList.Clear();
                targetList.AddRange(loaded);
            }
        }
        catch (Exception ex)
        {
            LastSyncError = $"[{collectionName}] {ex.Message}";
            Console.WriteLine($"[Firestore] Lỗi tải collection '{collectionName}': {ex.Message}");
        }
    }

    private static List<T> DeserializeSnapshot<T>(string collectionName, QuerySnapshot snapshot)
    {
        var loaded = new List<T>(snapshot.Count);
        foreach (var doc in snapshot.Documents)
        {
            try
            {
                var raw = doc.ToDictionary().ToDictionary(k => k.Key, v => FirestoreValueToClr(v.Value));
                var json = JsonSerializer.Serialize(raw);
                var item = JsonSerializer.Deserialize<T>(json, ResilientJsonOptions);
                if (item is not null) loaded.Add(item);
            }
            catch (Exception docEx)
            {
                Console.WriteLine($"[Firestore] Bỏ qua document lỗi '{collectionName}/{doc.Id}': {docEx.Message}");
            }
        }
        return loaded;
    }

    public async Task SyncCollectionAsync<T>(string collectionName, IEnumerable<T> items, Func<T, string> getId)
    {
        if (_db is null) return;

        var col = _db.Collection(collectionName);
        foreach (var item in items)
        {
            var id = getId(item);
            if (string.IsNullOrWhiteSpace(id)) continue;

            var json = JsonSerializer.Serialize(item);
            using var doc = JsonDocument.Parse(json);
            if (ToClrObject(doc.RootElement) is Dictionary<string, object?> dict)
            {
                await col.Document(id).SetAsync(dict, SetOptions.MergeAll);
            }
        }
    }

    private static object? FirestoreValueToClr(object? val) => val switch
    {
        Timestamp ts => ts.ToDateTimeOffset(),
        IDictionary<string, object> dict => dict.ToDictionary(k => k.Key, v => FirestoreValueToClr(v.Value)),
        IEnumerable<object> list => list.Select(FirestoreValueToClr).ToList(),
        _ => val
    };

    private static object? ToClrObject(JsonElement el) => el.ValueKind switch
    {
        JsonValueKind.Object => el.EnumerateObject().ToDictionary(p => p.Name, p => ToClrObject(p.Value)),
        JsonValueKind.Array => el.EnumerateArray().Select(ToClrObject).ToList(),
        JsonValueKind.String => el.GetString(),
        JsonValueKind.Number => el.TryGetInt64(out var l) ? l : el.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    private static string? ResolveInlineCredentialsJson()
    {
        foreach (var envKey in new[] { "FIREBASE_SERVICE_ACCOUNT_JSON", "GOOGLE_APPLICATION_CREDENTIALS" })
        {
            var raw = Environment.GetEnvironmentVariable(envKey)?.Trim();
            if (!string.IsNullOrWhiteSpace(raw) && raw.StartsWith('{') && raw.Contains("\"private_key\"", StringComparison.Ordinal))
            {
                return raw;
            }
        }
        return null;
    }

    private static string? ResolveCredentialsPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
            return explicitPath;

        var envPath = Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
        if (!string.IsNullOrWhiteSpace(envPath) && !envPath.TrimStart().StartsWith('{') && File.Exists(envPath))
            return envPath;

        if (File.Exists("/etc/secrets/firebase-adminsdk.json"))
            return "/etc/secrets/firebase-adminsdk.json";

        var fileName = "sora-pilates-1d050-firebase-adminsdk-fbsvc-c5284170cd.json";

        foreach (var startDir in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            if (string.IsNullOrWhiteSpace(startDir)) continue;
            var dir = new DirectoryInfo(startDir);
            for (var depth = 0; depth <= 6 && dir is not null; depth++, dir = dir.Parent)
            {
                var p1 = Path.Combine(dir.FullName, "firebase-adminsdk.json");
                if (File.Exists(p1)) return p1;

                var p2 = Path.Combine(dir.FullName, fileName);
                if (File.Exists(p2)) return p2;
            }
        }

        return null;
    }
}
