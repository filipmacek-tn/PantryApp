namespace PantryWeb.Services;

public enum ToastKind
{
    Success,
    Error,
    Info
}

public sealed record ToastMessage(Guid Id, string Text, ToastKind Kind);

public class ToastService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(4);

    public event Action<ToastMessage>? ShowRequested;
    public event Action<Guid>? HideRequested;

    public void Success(string text) => Show(text, ToastKind.Success);
    public void Error(string text) => Show(text, ToastKind.Error);
    public void Info(string text) => Show(text, ToastKind.Info);

    public void Show(string text, ToastKind kind = ToastKind.Info)
    {
        var message = new ToastMessage(Guid.NewGuid(), text, kind);
        ShowRequested?.Invoke(message);
        _ = HideLaterAsync(message.Id);
    }

    private async Task HideLaterAsync(Guid id)
    {
        await Task.Delay(Lifetime);
        HideRequested?.Invoke(id);
    }
}
