namespace App.Views;

// The mode of the app: real or mock. App.Host implements it. A switch saves the mode and restarts the app in it.
public interface IAppMode {
    bool Mock { get; }

    void Switch(bool mock);

    // Restarts the app in the other mode. Listener: the saved listener switch of real mode (--online or --offline).
    void Switch(bool mock, bool? listener);
}
