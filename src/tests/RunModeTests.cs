using App.Host;
using App.Views;
using Listener.Slices.GetListenerState;

namespace App.Tests;

// The three run modes: Offline, Online and Mock (RunModes), the --online and --offline start options, and the saved switch.
public sealed class RunModeTests {
    [TestCase(new[] { "--online" }, true, false, true)]
    [TestCase(new[] { "--offline" }, true, false, false)]
    [TestCase(new[] { "--online" }, false, false, true)]
    [TestCase(new[] { "--mock" }, false, true, null)]
    [TestCase(new string[0], true, true, null)]
    [TestCase(new[] { "--real" }, true, false, null)]
    public void Online_and_offline_are_real_mode_and_set_the_listener(string[] args, bool savedMock, bool mock, bool? listener) {
        var start = StartOptions.Parse(args, () => savedMock);

        Assert.That((start.Mock, start.Listener), Is.EqualTo((mock, listener)));
    }

    [TestCase(false, false, "Offline")]
    [TestCase(false, true, "Online")]
    [TestCase(true, false, "Mock")]
    [TestCase(true, true, "Mock")]
    public void The_run_mode_comes_from_the_mode_and_the_listener(bool mock, bool on, string expected) =>
        Assert.That(RunModes.Of(mock, on), Is.EqualTo(expected));

    static async Task UntilState(TestApp app, string state) =>
        await TestApp.Until(() => app.Bus.Send(new GetListenerStateRequest()).GetAwaiter().GetResult().State == state, $"state {state}");

    [Test]
    public async Task Offline_at_start_saves_the_listener_off_and_online_saves_it_on() {
        var offline = await TestApp.StartAsync(listener: false);
        await UntilState(offline, "Paused");

        var restart = await offline.RestartAsync();
        await UntilState(restart, "Paused");

        await restart.App.StopAsync();
        await restart.App.DisposeAsync();
        await using var online = await TestApp.StartAsync(folder: restart.Folder, listener: true);
        await UntilState(online, "Connected");
    }
}
