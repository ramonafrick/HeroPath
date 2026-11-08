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

    /// <summary>
    /// None of the given elements (by test id) overlaps another one. An id that is not in the page is a problem (a test must not pass because
    /// something it names vanished); an element that exists but takes no space (<c>display: none</c>) is skipped, because it cannot overlap.
    /// </summary>
    public static Task AssertNoOverlapAsync(IPage page, params string[] testIds) => AssertNoOverlapAsync(page, testIds, []);

    /// <summary>Same as above; the <paramref name="optionalTestIds"/> may be missing from the page (for example a button that only exists in some states).</summary>
    public static async Task AssertNoOverlapAsync(IPage page, IEnumerable<string> testIds, IEnumerable<string> optionalTestIds)
    {
        var problems = await page.EvaluateAsync<string[]>(@"([ids, optional]) => {
            const problems = [];
            const items = [];
            for (const id of [...ids, ...optional]) {
                const el = document.querySelector(`[data-testid='${id}']`);
                if (!el) {
                    if (!optional.includes(id)) {
                        problems.push(`${id} does not exist`);
                    }
                    continue;
                }
                const r = el.getBoundingClientRect();
                if (r.width > 0 && r.height > 0) {
                    items.push({ id, r });
                }
            }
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
        }", new[] { testIds.ToArray(), optionalTestIds.ToArray() });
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

    /// <summary>Every given element (by test id) lies completely inside the viewport at the current scroll position.</summary>
    public static async Task AssertFullyInViewportAsync(IPage page, params string[] testIds)
    {
        var problems = await page.EvaluateAsync<string[]>(@"(ids) => ids.flatMap(id => {
            const el = document.querySelector(`[data-testid='${id}']`);
            if (!el) {
                return [`${id} does not exist`];
            }
            const r = el.getBoundingClientRect();
            return r.left < -0.5 || r.top < -0.5 || r.right > innerWidth + 0.5 || r.bottom > innerHeight + 0.5
                ? [`${id} is not fully in the viewport: ${Math.round(r.left)},${Math.round(r.top)} .. ${Math.round(r.right)},${Math.round(r.bottom)} of ${innerWidth}x${innerHeight}`]
                : [];
        })", testIds);
        Assert.Empty(problems);
    }

    /// <summary>Landscape layout (M7 S2b): the board lies left of the panel and the panel is at least 21rem (336 px) wide.</summary>
    public static async Task AssertBoardLeftOfPanelAsync(IPage page, string boardId, string panelId)
    {
        var problem = await page.EvaluateAsync<string?>(@"([boardId, panelId]) => {
            const board = document.querySelector(`[data-testid='${boardId}']`).getBoundingClientRect();
            const panel = document.querySelector(`[data-testid='${panelId}']`).getBoundingClientRect();
            if (board.right > panel.left + 0.5) {
                return `board (right ${Math.round(board.right)}) is not left of the panel (left ${Math.round(panel.left)})`;
            }
            return panel.width < 335.5 ? `panel is only ${Math.round(panel.width)} px wide` : null;
        }", new[] { boardId, panelId });
        Assert.Null(problem);
    }

    /// <summary>
    /// After the page is scrolled to its end the board is still completely inside the viewport (it is sticky), then the page is scrolled back.
    /// Returns how far the page can scroll in px (0 means the page fits without scrolling).
    /// </summary>
    public static async Task<int> AssertBoardStaysInViewWhenScrolledAsync(IPage page, string boardId)
    {
        var scrollable = await page.EvaluateAsync<int>("() => { window.scrollTo(0, document.documentElement.scrollHeight); return Math.round(window.scrollY); }");
        await page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
        await AssertFullyInViewportAsync(page, boardId);
        await page.EvaluateAsync("() => window.scrollTo(0, 0)");
        await page.EvaluateAsync("() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
        return scrollable;
    }

    /// <summary>
    /// The level name and the hero name are shown completely: no text is cut off (scrollWidth and scrollHeight within the box) and neither one
    /// ends in an ellipsis. Where the heading is visually hidden because the level picker names the level (landscape), it only has to be hidden
    /// by the clip technique (1x1 px) and the picker has to be visible.
    /// </summary>
    public static async Task AssertNamesNotClippedAsync(IPage page)
    {
        var problems = await page.EvaluateAsync<string[]>(@"() => {
            const problems = [];
            const hero = document.querySelector('[data-testid=hero-badge-name]');
            const level = document.querySelector('[data-testid=level-name]');
            const head = document.querySelector('[data-testid=hero-badge]').getBoundingClientRect();
            const check = (id, e) => {
                const style = getComputedStyle(e);
                const r = e.getBoundingClientRect();
                if (e.scrollWidth > e.clientWidth + 1 || e.scrollHeight > e.clientHeight + 1) {
                    problems.push(`${id} is clipped: scroll ${e.scrollWidth}x${e.scrollHeight} > client ${e.clientWidth}x${e.clientHeight}`);
                }
                if (style.textOverflow === 'ellipsis') {
                    problems.push(`${id} has text-overflow: ellipsis`);
                }
                if (r.left < -0.5 || r.right > innerWidth + 0.5) {
                    problems.push(`${id} sticks out of the viewport (${Math.round(r.left)}..${Math.round(r.right)})`);
                }
            };
            check('hero-badge-name', hero);
            const heroBox = hero.getBoundingClientRect();
            if (heroBox.left < head.left - 0.5 || heroBox.right > head.right + 0.5) {
                problems.push(`hero name leaves its badge: ${Math.round(heroBox.left)}..${Math.round(heroBox.right)} of ${Math.round(head.left)}..${Math.round(head.right)}`);
            }
            const change = document.querySelector('[data-testid=hero-change]').getBoundingClientRect();
            const overlapX = Math.min(heroBox.right, change.right) - Math.max(heroBox.left, change.left);
            const overlapY = Math.min(heroBox.bottom, change.bottom) - Math.max(heroBox.top, change.top);
            if (overlapX > 1 && overlapY > 1) {
                problems.push('hero name overlaps the change button');
            }
            const levelBox = level.getBoundingClientRect();
            if (levelBox.width <= 2) {
                const picker = document.querySelector('[data-testid=level-picker]').getBoundingClientRect();
                if (picker.width < 40 || picker.height < 20) {
                    problems.push('the level heading is hidden but the level picker is not visible');
                }
            } else {
                check('level-name', level);
            }
            return problems;
        }");
        Assert.Empty(problems);
    }
}
