namespace HeroPath.Maui.Services;

/// <summary>
/// Runs the startup loading steps one after the other. A step that throws is skipped, so the app always starts with the defaults
/// of that step instead of a blank screen. The exception is dropped on purpose: it is neither logged nor shown to the child.
/// </summary>
internal static class StartupSteps
{
    public static async Task RunAsync(params IReadOnlyList<Func<Task>> steps)
    {
        foreach (var step in steps)
        {
            try
            {
                await step();
            }
            catch (Exception)
            {
            }
        }
    }
}
