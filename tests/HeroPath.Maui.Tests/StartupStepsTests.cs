using HeroPath.Maui.Services;

namespace HeroPath.Maui.Tests;

public sealed class StartupStepsTests
{
    [Fact]
    public async Task RunAsync_RunsEveryStepInOrder()
    {
        var calls = new List<int>();

        await StartupSteps.RunAsync(
            () => Record(calls, 1),
            () => Record(calls, 2),
            () => Record(calls, 3));

        Assert.Equal([1, 2, 3], calls);
    }

    [Fact]
    public async Task RunAsync_ASynchronouslyThrowingStep_DoesNotStopTheOthers()
    {
        var calls = new List<int>();

        await StartupSteps.RunAsync(
            () => throw new InvalidOperationException("secret hero name"),
            () => Record(calls, 2),
            () => Record(calls, 3));

        Assert.Equal([2, 3], calls);
    }

    [Fact]
    public async Task RunAsync_AnAsyncFailingStep_DoesNotStopTheOthers()
    {
        var calls = new List<int>();

        await StartupSteps.RunAsync(
            () => Record(calls, 1),
            async () =>
            {
                await Task.Yield();
                throw new IOException("disk");
            },
            () => Record(calls, 3));

        Assert.Equal([1, 3], calls);
    }

    [Fact]
    public async Task RunAsync_AllStepsFailing_StillCompletes() =>
        await StartupSteps.RunAsync(
            () => throw new InvalidOperationException(),
            () => Task.FromException(new IOException()),
            () => throw new OperationCanceledException());

    [Fact]
    public async Task RunAsync_NoSteps_Completes() => await StartupSteps.RunAsync();

    private static Task Record(List<int> calls, int number)
    {
        calls.Add(number);
        return Task.CompletedTask;
    }
}
