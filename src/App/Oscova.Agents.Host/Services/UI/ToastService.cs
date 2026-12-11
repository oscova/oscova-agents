namespace Oscova.Agents.Host.Services.UI;

public class ToastService : IToastService
{
    private static readonly TimeSpan DefaultToastTimeout = TimeSpan.FromSeconds(4);

    public void Show(string message)
    {
        ToastShowing?.Invoke(this, new ToastEventArgs { Message = message, Type = ToastType.Info, Duration = DefaultToastTimeout });
    }

    public void Show(string message, ToastType toastType)
    {
        ToastShowing?.Invoke(this, new ToastEventArgs { Message = message, Type = toastType, Duration = DefaultToastTimeout });
    }

    public void Show(string message, ToastType toastType, TimeSpan duration, string? actionLabel = null, Func<Task>? action = null, string? key = null)
    {
        ToastShowing?.Invoke(this, new ToastEventArgs { Message = message, Type = toastType, Duration = duration, ActionLabel = actionLabel, Action = action, Key = key });
    }

    public event EventHandler<ToastEventArgs>? ToastShowing;
}
