namespace PilatesStudio.Web.Extensions;

public sealed record SoraConfirmRequest(
    string Title,
    string Message,
    string ConfirmText,
    string CancelText,
    bool IsDanger,
    TaskCompletionSource<bool> Completion);

public sealed record SoraToastItem(
    string Id,
    string Title,
    string Message,
    string Kind, // "ok" | "warn" | "err"
    DateTimeOffset CreatedAtUtc);

/// <summary>
/// Dịch vụ hiển thị Popup xác nhận thao tác (Xóa / Hủy / Khóa / Duyệt) và Popup thông báo kết quả nổi trên màn hình.
/// Đăng ký Scoped theo từng phiên Blazor Server để độc lập giữa các người dùng.
/// </summary>
public sealed class SoraDialogService : IDisposable
{
    private readonly List<SoraToastItem> _toasts = new();
    private readonly object _lock = new();
    private bool _disposed;

    public SoraConfirmRequest? CurrentConfirm { get; private set; }

    public IReadOnlyList<SoraToastItem> Toasts
    {
        get
        {
            lock (_lock) return _toasts.ToList();
        }
    }

    public event Action? OnChanged;

    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText = "Xác nhận",
        string cancelText = "Hủy bỏ",
        bool isDanger = false)
    {
        CurrentConfirm?.Completion.TrySetResult(false);

        var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        CurrentConfirm = new SoraConfirmRequest(title, message, confirmText, cancelText, isDanger, tcs);
        NotifyStateChanged();
        return tcs.Task;
    }

    public void ResolveConfirm(bool accepted)
    {
        var active = CurrentConfirm;
        CurrentConfirm = null;
        NotifyStateChanged();
        active?.Completion.TrySetResult(accepted);
    }

    public void Notify(string? message, bool isSuccess = true, string? title = null, int durationMs = 4200)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        var kind = isSuccess ? "ok" : "err";
        var resolvedTitle = title ?? (isSuccess ? "Thực hiện thành công" : "Không thể thực hiện");
        ShowToast(resolvedTitle, message.Trim(), kind, durationMs);
    }

    public void NotifyWarning(string? message, string title = "Lưu ý", int durationMs = 4500)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        ShowToast(title, message.Trim(), "warn", durationMs);
    }

    private void ShowToast(string title, string message, string kind, int durationMs)
    {
        var item = new SoraToastItem(Guid.NewGuid().ToString("N")[..8], title, message, kind, DateTimeOffset.UtcNow);
        lock (_lock)
        {
            _toasts.Insert(0, item);
            if (_toasts.Count > 4)
            {
                _toasts.RemoveRange(4, _toasts.Count - 4);
            }
        }
        NotifyStateChanged();

        _ = AutoDismissAsync(item.Id, Math.Clamp(durationMs, 1800, 10000));
    }

    public void DismissToast(string id)
    {
        var removed = false;
        lock (_lock)
        {
            removed = _toasts.RemoveAll(t => t.Id == id) > 0;
        }
        if (removed) NotifyStateChanged();
    }

    private async Task AutoDismissAsync(string id, int delayMs)
    {
        try
        {
            await Task.Delay(delayMs);
            if (_disposed) return;
            DismissToast(id);
        }
        catch { }
    }

    private void NotifyStateChanged()
    {
        if (_disposed) return;
        OnChanged?.Invoke();
    }

    public void Dispose()
    {
        _disposed = true;
        CurrentConfirm?.Completion.TrySetResult(false);
        CurrentConfirm = null;
    }
}

