namespace HeroPath.E2E.Infrastructure;

/// <summary>
/// Walks the Tab order of the play page's side panel with the real keyboard and compares it with the visual order of the control groups
/// (level picker, palette, buttons, tempo, shortcut/next-level row, program).
/// </summary>
public static class TabOrder
{
    private const string GroupScript = @"() => {
        const e = document.activeElement;
        if (!e || !e.closest('[data-testid=side-panel]')) {
            return null;
        }
        const id = e.dataset.testid ?? '';
        let group = 'program';
        if (e.closest('[data-testid=level-picker]')) group = 'picker';
        else if (e.closest('[data-testid=palette]')) group = 'palette';
        else if (['control-play', 'control-debug', 'control-reset'].includes(id)) group = 'buttons';
        else if (id === 'control-tempo') group = 'tempo';
        else if (e.closest('[data-testid=side-actions]')) group = 'actions';
        const r = e.getBoundingClientRect();
        const panel = document.querySelector('[data-testid=side-panel]').getBoundingClientRect();
        return { group, id, top: r.top + scrollY, left: r.left, mid: panel.left + panel.width / 2 };
    }";

    public sealed record Result(string[] Tab, string[] Visual, string[] Elements);

    /// <summary>Starts at the hero-change button (the last focusable element before the side panel) and presses Tab until focus leaves the panel.</summary>
    public static async Task<Result> WalkAsync(IPage page)
    {
        await page.GetByTestId("hero-change").FocusAsync();
        var seen = new List<(string Group, string Id, double Top, double Left, double Mid)>();
        for (var i = 0; i < 120; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            var info = await page.EvaluateAsync<System.Text.Json.JsonElement?>(GroupScript);
            if (info is not { ValueKind: System.Text.Json.JsonValueKind.Object } value)
            {
                if (seen.Count > 0)
                {
                    break;
                }

                continue;
            }

            seen.Add((value.GetProperty("group").GetString()!, value.GetProperty("id").GetString()!, value.GetProperty("top").GetDouble(), value.GetProperty("left").GetDouble(), value.GetProperty("mid").GetDouble()));
        }

        var tab = seen.Select(s => s.Group).Distinct().ToArray();
        var visual = seen
            .GroupBy(s => s.Group)
            .Select(g => (Group: g.Key, Column: g.Min(s => s.Left) > g.First().Mid ? 1 : 0, Top: g.Min(s => s.Top)))
            .OrderBy(g => g.Column)
            .ThenBy(g => g.Top)
            .Select(g => g.Group)
            .ToArray();
        return new Result(tab, visual, [.. seen.Select(s => $"{s.Id}@{s.Top:0}")]);
    }
}
