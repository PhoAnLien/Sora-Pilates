using System.Text.Json;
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
/// Dịch vụ kết nối & đồng bộ hai chiều (nạp khi khởi động + ghi tức thời khi có thay đổi) với Google Cloud Firestore (sora-pilates-1d050).
/// </summary>
public sealed class FirestoreSyncService : IStudioPersistenceNotifier
{
    private const string ProjectId = "sora-pilates-1d050";
    private readonly FirestoreDb? _db;
    private readonly Channel<PersistenceWorkItem> _writeChannel = Channel.CreateUnbounded<PersistenceWorkItem>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public bool IsConnected => _db is not null;

    private sealed record PersistenceWorkItem(
        bool IsDelete,
        string CollectionName,
        string? DocumentId,
        List<(string Id, Dictionary<string, object?> Data)>? Upserts);

    public FirestoreSyncService(string? credentialsPath = null)
    {
        try
        {
            var resolvedPath = ResolveCredentialsPath(credentialsPath);
            if (!string.IsNullOrWhiteSpace(resolvedPath) && File.Exists(resolvedPath))
            {
                Environment.SetEnvironmentVariable("FIRESTORE_EMULATOR_HOST", null);
                Environment.SetEnvironmentVariable("HTTP_PROXY", null);
                Environment.SetEnvironmentVariable("HTTPS_PROXY", null);
                System.Net.Http.HttpClient.DefaultProxy = new System.Net.WebProxy();
                Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", resolvedPath);
                _db = new FirestoreDbBuilder
                {
                    ProjectId = ProjectId,
                    DatabaseId = "sorapilates",
                    EmulatorDetection = Google.Api.Gax.EmulatorDetection.None
                }.Build();
                _ = Task.Run(ProcessWriteQueueAsync);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Firestore] Lỗi khởi tạo: {ex.Message}");
            _db = null;
        }
    }

    public async Task SyncInitialDataAsync(InMemoryStudioStore store)
    {
        if (_db is null) return;

        store.SetPersistenceSuppressed(true);
        try
        {
            // Đồng bộ đầy đủ tất cả phân hệ theo CodeFirstModelCatalog
            await LoadOrSeedCollectionAsync("users", store.UserAccounts, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("branches", store.Branches, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("rooms", store.Rooms, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("instructors", store.Instructors, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("members", store.Members, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("leads", store.Leads, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("packageDefinitions", store.PackageDefinitions, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("memberPackages", store.MemberPackages, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("sessionLedger", store.SessionLedger, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("classSessions", store.Sessions, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("bookings", store.Bookings, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("waitlistEntries", store.Waitlist, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("vouchers", store.Vouchers, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("voucherRedemptions", store.VoucherRedemptions, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("registrationOrders", store.RegistrationOrders, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("refunds", store.RefundRequests, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("cashierShiftClosures", store.ShiftClosures, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("classRatings", store.ClassRatings, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("ratingFollowUps", store.RatingFollowUps, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("newsArticles", store.NewsArticles, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("customerCohorts", store.CustomerCohorts, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("timesheets", store.Timesheets, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("substituteRequests", store.SubstituteRequests, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("payrollPeriods", store.PayrollPeriods, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("payrollLines", store.PayrollAdjustments, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("notificationTemplates", store.NotificationTemplates, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("notificationLogs", store.NotificationLogs, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("auditLogs", store.AuditLogs, x => x.Id, store.SyncLock);
            await LoadOrSeedCollectionAsync("staffAlerts", store.StaffAlerts, x => x.Id, store.SyncLock);
        }
        finally
        {
            store.SetPersistenceSuppressed(false);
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
                if (upserts is { Count: > 0 })
                {
                    workItems.Add(new PersistenceWorkItem(false, colName, null, upserts));
                }
            }
        }

        foreach (var item in workItems)
        {
            _writeChannel.Writer.TryWrite(item);
        }
    }

    public void EnqueueDocumentDelete(string collectionName, string documentId)
    {
        if (_db is null || string.IsNullOrWhiteSpace(documentId)) return;
        _writeChannel.Writer.TryWrite(new PersistenceWorkItem(true, collectionName, documentId, null));
    }

    private async Task ProcessWriteQueueAsync()
    {
        if (_db is null) return;

        await foreach (var item in _writeChannel.Reader.ReadAllAsync())
        {
            try
            {
                var col = _db.Collection(item.CollectionName);
                if (item.IsDelete && !string.IsNullOrWhiteSpace(item.DocumentId))
                {
                    await col.Document(item.DocumentId).DeleteAsync();
                }
                else if (item.Upserts is not null)
                {
                    foreach (var (id, dict) in item.Upserts)
                    {
                        await col.Document(id).SetAsync(dict, SetOptions.MergeAll);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Firestore] Lỗi ghi '{item.CollectionName}': {ex.Message}");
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

    private async Task LoadOrSeedCollectionAsync<T>(string collectionName, List<T> targetList, Func<T, string> getId, object syncLock)
    {
        if (_db is null) return;

        var col = _db.Collection(collectionName);
        var snapshot = await col.GetSnapshotAsync();
        var loaded = new List<T>();
        foreach (var doc in snapshot.Documents)
        {
            var raw = doc.ToDictionary().ToDictionary(k => k.Key, v => FirestoreValueToClr(v.Value));
            var json = JsonSerializer.Serialize(raw);
            var item = JsonSerializer.Deserialize<T>(json);
            if (item is not null) loaded.Add(item);
        }

        lock (syncLock)
        {
            targetList.Clear();
            targetList.AddRange(loaded);
        }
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

    private static string? ResolveCredentialsPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
            return explicitPath;

        var envPath = Environment.GetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS");
        if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            return envPath;

        var fileName = "sora-pilates-1d050-firebase-adminsdk-fbsvc-c5284170cd.json";
        var candidates = new[]
        {
            "/etc/secrets/firebase-adminsdk.json",
            Path.Combine(Directory.GetCurrentDirectory(), "firebase-adminsdk.json"),
            Path.Combine(Directory.GetCurrentDirectory(), fileName),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "..", fileName),
            Path.Combine(AppContext.BaseDirectory, fileName)
        };

        return candidates.FirstOrDefault(File.Exists);
    }
}
