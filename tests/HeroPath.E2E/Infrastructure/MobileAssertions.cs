namespace HeroPath.E2E.Infrastructure;

/// <summary>Geometry checks for phone and tablet viewports (M7 S2): no sideways scroll, no overlap, big tap targets, reachable controls.</summary>
public static class MobileAssertions
{
    /// <summary>The page is not wider than the viewport and nothing visible sticks out of it to the left or right.</summary>
    public static async Task AssertNoHorizontalOverflowAsync(IPage page)
    {
        var problems = await page.EvaluateAsync<string[]>(@"() => {
            const problems = [];
            const doc = document.documentElement;
            const width = doc.clientWidth;
            if (doc.scrollWidth > width) {
                problems.push(`document scrolls sideways: scrollWidth ${doc.scrollWidth} > ${width}`);
            }
            if (document.body.scrollWidth > width) {
                problems.push(`body scrolls sideways: scrollWidth ${document.body.scrollWidth} > ${width}`);
            }
            for (const e of document.querySelectorAll('body *')) {
                if (e.closest('svg') || e.closest('.editor-sr-only') || e.closest('#blazor-error-ui') || e.closest('[data-testid=success-confetti]')) {
                    continue;
                }
                const r = e.getBoundingClientRect();
                if (r.width === 0 || r.height === 0) {
                    continue;
                }
                if (r.left < -0.5 || r.right > width + 0.5) {
                    problems.push(`${e.dataset.testid ?? e.tagName + '.' + e.className} sticks out: ${Math.round(r.left)}..${Math.round(r.right)} of ${width}`);
                }
            }
            return problems.slice(0, 12);
        }");
        Assert.Empty(problems);
    }

    /// <summary>None of the given elements (by test id, those that exist and are visible) overlaps another one.</summary>
    public static async Task AssertNoOverlapAsync(IPage page, params string[] testIds)
    {
        var problems = await page.EvaluateAsync<string[]>(@"(ids) => {
            const items = ids
                .map(id => ({ id, el: document.querySelector(`[data-testid='${id}']`) }))
                .filter(i => i.el)
                .map(i => ({ id: i.id, r: i.el.getBoundingClientRect() }))
                .filter(i => i.r.width > 0 && i.r.height > 0);
            const problems = [];
            for (let a = 0; a < items.length; a++) {
                for (let b = a + 1; b < items.length; b++) {
                    const x = Math.min(items[a].r.right, items[b].r.right) - Math.max(items[a].r.left, items[b].r.left);
                    const y = Math.min(items[a].r.bottom, items[b].r.bottom) - Math.max(items[a].r.top, items[b].r.top);
                    if (x > 1 && y > 1) {
                        problems.push(`${items[a].id} overlaps ${items[b].id} (${Math.round(x)}x${Math.round(y)})`);
                    }
                }
            }
            return problems;
        }", testIds);
        Assert.Empty(problems);
    }

    /// <summary>
    /// Every visible button, link, select, summary and text input is at least 44x44 px. Editor board cells (<c>button.cell</c>, documented
    /// exception) the checkbox (its label is the target) and the invisible file input (its label.import-button is checked instead) are skipped.
    /// </summary>
    public static async Task AssertTapTargetsAsync(IPage page)
    {
        var small = await page.EvaluateAsync<string[]>(@"() => [...document.querySelectorAll('button, a[href], select, summary, label.import-button, input:not([type=hidden]):not([type=checkbox]):not([type=file])')]
            .filter(e => !e.matches('button.cell') && !e.closest('.editor-sr-only'))
            .map(e => ({ e, r: e.getBoundingClientRect() }))
            .filter(x => x.r.width > 0 && x.r.height > 0 && (x.r.width < 43.5 || x.r.height < 43.5))
            .map(x => `${x.e.dataset.testid ?? x.e.tagName}: ${x.r.width.toFixed(1)}x${x.r.height.toFixed(1)}`)");
        Assert.Empty(small);
    }

    /// <summary>
    /// The control can be scrolled into view and, once there, is the element a finger would hit at its centre (nothing lies on top of it).
    /// </summary>
    public static async Task AssertReachableAsync(IPage page, params string[] testIds)
    {
        foreach (var id in testIds)
        {
            var locator = page.GetByTestId(id).First;
            await locator.ScrollIntoViewIfNeededAsync();
            var problem = await page.EvaluateAsync<string?>(@"(id) => {
                const el = document.querySelector(`[data-testid='${id}']`);
                const r = el.getBoundingClientRect();
                const left = Math.max(r.left, 0), right = Math.min(r.right, innerWidth);
                const top = Math.max(r.top, 0), bottom = Math.min(r.bottom, innerHeight);
                if (right - left < 4 || bottom - top < 4) {
                    return `${id} is not inside the viewport after scrolling (${Math.round(r.left)},${Math.round(r.top)} ${Math.round(r.width)}x${Math.round(r.height)})`;
                }
                const hit = document.elementFromPoint((left + right) / 2, (top + bottom) / 2);
                return hit && (el.contains(hit) || hit.contains(el) && hit.tagName === 'LABEL') ? null : `${id} is covered by ${hit?.dataset?.testid ?? hit?.tagName}`;
            }", id);
            Assert.Null(problem);
        }
    }
}
