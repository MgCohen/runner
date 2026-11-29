using Listener.Presenters;

namespace App.Views;

// The three ways to run the app, for the selector of the widget, the tray menu and the CLI.
// Offline: real mode, listener off. Online: real mode, listener on. Mock: fake inbox, Notion and Claude, with its own data.
// Offline and Online change the saved listener switch. A change to or from Mock restarts the app.
public static class RunModes {
    public const string Offline = "Offline";
    public const string Online = "Online";
    public const string Mock = "Mock";

    public static readonly IReadOnlyList<string> All = [Offline, Online, Mock];

    public static string Of(bool mock, bool listenerOn) => mock ? Mock : listenerOn ? Online : Offline;

    public static async Task SelectAsync(string runMode, IAppMode mode, ListenerPresenter listener) {
        ArgumentNullException.ThrowIfNull(mode);
        ArgumentNullException.ThrowIfNull(listener);
        if (string.Equals(runMode, Mock, StringComparison.OrdinalIgnoreCase)) {
            mode.Switch(true);
            return;
        }
        var on = string.Equals(runMode, Online, StringComparison.OrdinalIgnoreCase);
        if (!on && !string.Equals(runMode, Offline, StringComparison.OrdinalIgnoreCase)) {
            throw new ArgumentException($"Unknown run mode '{runMode}'.", nameof(runMode));
        }
        if (mode.Mock) {
            mode.Switch(false, on);
        } else if (listener.On != on) {
            await listener.SetAsync(on);
        }
    }
}
