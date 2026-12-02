namespace PantryWeb.Services;

public sealed record ConfirmRequest(
    string Title,
    string Message,
    string ConfirmText,
    string CancelText,
    bool Danger);

public class DialogService
{
    private TaskCompletionSource<bool>? _pending;

    public event Action<ConfirmRequest>? ShowRequested;
    public event Action? HideRequested;

    public Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText = "Potwierdź",
        string cancelText = "Anuluj",
        bool danger = false)
    {
        _pending?.TrySetResult(false);
        _pending = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        ShowRequested?.Invoke(new ConfirmRequest(title, message, confirmText, cancelText, danger));
        return _pending.Task;
    }

    public void Resolve(bool result)
    {
        _pending?.TrySetResult(result);
        _pending = null;
        HideRequested?.Invoke();
    }
}
