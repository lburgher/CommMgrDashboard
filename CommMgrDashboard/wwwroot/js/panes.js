'use strict';

// ============================================================
// Panes page: several dashboards at once.
//
// Each pane is an <iframe> showing the dashboard page itself in embedded
// mode (/?db=...&tab=...&embed=1), so each one keeps its own database,
// tab and refresh timers, exactly as a single page does.
//
// The layout and each pane's database and tab are kept:
//   - in the address: ?layout=2v&p=AdsProd/DispatchProdDB01*OVERVIEW&p=...
//     (so a bookmark opens the same set of panes), and
//   - in this browser (localStorage), for the next visit to /Dashboard/Panes.
// ============================================================

(function () {

    const STORAGE_KEY = 'commmgr-panes';
    const LAYOUTS = { '1': 1, '2v': 2, '2h': 2, '3v': 3, '4': 4 };
    const SEPARATOR = '*';

    const config = window.panesConfig || {};
    const $panes = $('#panes');

    /** { layout: '2v', panes: [ { db: 'Instance/Database', tab: 'OVERVIEW' }, ... ] } */
    let state = null;

    // --- Loading and saving the state --------------------------------------

    function fromAddress() {
        const params = new URLSearchParams(window.location.search);
        const layout = params.get('layout');
        const panes = params.getAll('p').map(function (value) {
            const i = value.lastIndexOf(SEPARATOR);
            return i < 0 ? { db: value, tab: 'OVERVIEW' } : { db: value.substring(0, i), tab: value.substring(i + 1) || 'OVERVIEW' };
        });
        return layout && LAYOUTS[layout] ? { layout: layout, panes: panes } : null;
    }

    function fromStorage() {
        try {
            const saved = JSON.parse(window.localStorage.getItem(STORAGE_KEY) || 'null');
            return saved && LAYOUTS[saved.layout] && Array.isArray(saved.panes) ? saved : null;
        } catch (e) {
            return null;
        }
    }

    function save() {
        try {
            window.localStorage.setItem(STORAGE_KEY, JSON.stringify(state));
        } catch (e) {
            // Storage unavailable: the address still holds the state.
        }

        const params = new URLSearchParams();
        params.set('layout', state.layout);
        visiblePanes().forEach(function (p) {
            params.append('p', `${p.db}${SEPARATOR}${p.tab}`);
        });
        window.history.replaceState(null, '', `${window.location.pathname}?${params.toString()}`);

        // The browser tab's title lists the panes' tabs, e.g. "QMSG+QIVR+MSG+IVR - CommMgr".
        document.title = `${visiblePanes().map(function (p) { return p.tab || 'OVERVIEW'; }).join('+')} - CommMgr`;
    }

    /** The panes the current layout shows (state keeps up to 4, so switching layouts loses nothing). */
    function visiblePanes() {
        return state.panes.slice(0, LAYOUTS[state.layout]);
    }

    /** Makes sure there is a database and tab for each pane the layout needs. */
    function fillPanes() {
        while (state.panes.length < LAYOUTS[state.layout]) {
            const first = state.panes[0];
            state.panes.push({ db: first ? first.db : config.defaultKey, tab: 'OVERVIEW' });
        }
        state.panes.forEach(function (p) {
            if (!p.db) p.db = config.defaultKey;
            if (!p.tab) p.tab = 'OVERVIEW';
        });
    }

    // --- Building the panes -------------------------------------------------

    function paneUrl(pane, embedded) {
        const params = new URLSearchParams();
        if (pane.db) params.set('db', pane.db);
        if (pane.tab && pane.tab !== 'OVERVIEW') params.set('tab', pane.tab);
        if (embedded) params.set('embed', '1');
        return `/?${params.toString()}`;
    }

    function render() {
        fillPanes();

        $panes.removeClass('layout-1 layout-2v layout-2h layout-3v layout-4 has-max')
              .addClass(`layout-${state.layout}`)
              .empty();

        visiblePanes().forEach(function (pane, index) {
            const $pane = $('<div class="pane">').attr('data-index', index);

            const $bar = $('<div class="pane-bar">');
            $('<span class="pane-number">').text(index + 1).appendTo($bar);
            $('<span class="pane-title">').text('Loading...').appendTo($bar);

            const $tools = $('<span class="pane-tools">').appendTo($bar);
            $('<button type="button" class="pane-tool" title="Reload this pane"><i class="fa fa-refresh"></i></button>')
                .on('click', function () { reloadPane(index); })
                .appendTo($tools);
            $('<button type="button" class="pane-tool pane-max" title="Fill the window with this pane (click again to go back)"><i class="fa fa-expand"></i></button>')
                .on('click', function () { toggleMaximize(index); })
                .appendTo($tools);
            $('<button type="button" class="pane-tool" title="Open this pane as a full page in a new browser tab"><i class="fa fa-external-link"></i></button>')
                .on('click', function () { window.open(paneUrl(state.panes[index], false), '_blank'); })
                .appendTo($tools);

            const $frame = $('<iframe class="pane-frame">')
                .attr('src', paneUrl(pane, true))
                .attr('title', `Pane ${index + 1}`)
                .on('load', function () { syncPane(index); });

            $pane.append($bar, $frame).appendTo($panes);
        });

        $('.panes-toolbar [data-layout]').removeClass('active')
            .filter(`[data-layout="${state.layout}"]`).addClass('active');

        save();
    }

    function frameOf(index) {
        return $panes.find(`.pane[data-index="${index}"] iframe`)[0];
    }

    function reloadPane(index) {
        const frame = frameOf(index);
        if (frame) frame.src = paneUrl(state.panes[index], true);
    }

    function toggleMaximize(index) {
        const $pane = $panes.find(`.pane[data-index="${index}"]`);
        const maximize = !$pane.hasClass('maximized');

        $panes.find('.pane').removeClass('maximized');
        $panes.toggleClass('has-max', maximize);
        if (maximize) $pane.addClass('maximized');

        $panes.find('.pane-max i').attr('class', 'fa fa-expand');
        if (maximize) $pane.find('.pane-max i').attr('class', 'fa fa-compress');
    }

    // --- Following what each pane shows -------------------------------------

    /**
     * Reads a pane's database and tab from its own address (the dashboard keeps it up to date
     * as you switch tabs or databases) and shows its database in the pane's bar.
     */
    function syncPane(index) {
        const frame = frameOf(index);
        if (!frame) return;

        let changed = false;
        try {
            const win = frame.contentWindow;
            const params = new URLSearchParams(win.location.search);
            const db = params.get('db') || (win.commMgr || {}).db || state.panes[index].db;
            const tab = params.get('tab') || 'OVERVIEW';

            if (db !== state.panes[index].db || tab !== state.panes[index].tab) {
                state.panes[index] = { db: db, tab: tab };
                changed = true;
            }

            const cm = win.commMgr || {};
            const color = win.getComputedStyle(win.document.documentElement).getPropertyValue('--db-color').trim();
            const $pane = $panes.find(`.pane[data-index="${index}"]`);
            $pane.find('.pane-title').text(`${cm.label || db}${tab !== 'OVERVIEW' ? '  /  ' + tab : ''}`);
            if (color) $pane.css('--pane-color', color);
            $pane.toggleClass('pane-protected', cm.isProtected === true);
        } catch (e) {
            // The pane is still loading, or showed an error page.
        }

        if (changed) save();
    }

    function syncAll() {
        visiblePanes().forEach(function (_, index) { syncPane(index); });
    }

    // --- Start ------------------------------------------------------------

    state = fromAddress() || fromStorage() || { layout: '2v', panes: [] };

    $('.panes-toolbar [data-layout]').on('click', function () {
        state.layout = $(this).attr('data-layout');
        render();
    });

    render();
    setInterval(syncAll, 1500);

    // The grid fills the window below the top bar.
    function fitPanes() {
        const top = $panes.offset().top;
        $panes.css('height', `${Math.max(400, window.innerHeight - top - 8)}px`);
    }
    fitPanes();
    $(window).on('resize', fitPanes);
})();
