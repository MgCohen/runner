using App.Views;

namespace App.Host;

// The IAppMode of the views and of the CLI command "mode". Program sets Restart: it saves the mode, stops the app
// and starts it again in the other mode.
public sealed class AppMode(bool mock) : IAppMode {
    public bool Mock => mock;

    // The new mode, and for real mode the listener switch to save (null: keep the saved switch).
    public Action<bool, bool?>? Restart { get; set; }

    public void Switch(bool mock) => Switch(mock, null);

    public void Switch(bool mock, bool? listener) {
        if (mock != Mock) {
            Restart?.Invoke(mock, mock ? null : listener);
        }
    }
}
