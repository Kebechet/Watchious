import Toybox.Graphics;
import Toybox.Lang;
import Toybox.System;
import Toybox.WatchUi;

class PageEntry {
    var route as String;
    var state as ComponentState;
    var focus as RenderNode? = null;

    function initialize(route as String, state as ComponentState) {
        self.route = route;
        self.state = state;
    }
}

// Draws the page on top of the stack: a column of labels and buttons, with the focused button in the middle.
class HostView extends WatchUi.View {
    private var _pages as Array<PageEntry> = [];
    // The labels and buttons of the page, in their order. Null after a change.
    private var _rows as Array<RenderNode>? = null;

    function initialize() {
        View.initialize();
    }

    function open(route as String) as Void {
        var state = new ComponentState(Routes.createPage(route));
        _pages.add(new PageEntry(route, state));
        state.start();
        onNodesChanged();
    }

    function goBack() as Boolean {
        if (_pages.size() == 1) {
            return false;
        }

        var page = getPage();
        _pages.remove(page);
        page.state.dispose();
        onNodesChanged();
        return true;
    }

    function onNodesChanged() as Void {
        _rows = null;
        WatchUi.requestUpdate();
    }

    function select() as Boolean {
        getRows();
        var button = getPage().focus;
        if (button == null) {
            return false;
        }

        (button.receiver as Component).handleEventAsync(button.onClick as Object);
        return true;
    }

    function next() as Boolean {
        return moveFocus(1);
    }

    function previous() as Boolean {
        return moveFocus(-1);
    }

    function isWorkout() as Boolean {
        return getPage().route.equals("/workout");
    }

    function onShow() as Void {
        $.measurement.setInput(self);
    }

    function onUpdate(dc as Dc) as Void {
        var start = System.getTimer();
        var rows = getRows();
        dc.setColor(Graphics.COLOR_WHITE, Graphics.COLOR_BLACK);
        dc.clear();
        var focus = getPage().focus;
        var rowHeight = dc.getFontHeight(Graphics.FONT_SMALL) + 8;
        var y = (dc.getHeight() - rows.size() * rowHeight) / 2;
        if (y < 0) {
            y = (dc.getHeight() - rowHeight) / 2 - (focus == null ? 0 : rows.indexOf(focus)) * rowHeight;
        }

        for (var i = 0; i < rows.size(); i++) {
            if (y + rowHeight > 0 && y < dc.getHeight()) {
                if (rows[i] == focus) {
                    dc.fillRectangle(0, y, dc.getWidth(), rowHeight);
                    dc.setColor(Graphics.COLOR_BLACK, Graphics.COLOR_TRANSPARENT);
                } else {
                    dc.setColor(Graphics.COLOR_WHITE, Graphics.COLOR_TRANSPARENT);
                }

                dc.drawText(dc.getWidth() / 2, y + rowHeight / 2, Graphics.FONT_SMALL, rows[i].text,
                    Graphics.TEXT_JUSTIFY_CENTER | Graphics.TEXT_JUSTIFY_VCENTER);
                dc.setColor(Graphics.COLOR_WHITE, Graphics.COLOR_TRANSPARENT);
            }

            y += rowHeight;
        }

        $.measurement.onDrawn(System.getTimer() - start);
    }

    private function getPage() as PageEntry {
        return _pages[_pages.size() - 1];
    }

    private function getRows() as Array<RenderNode> {
        if (_rows == null) {
            var rows = [] as Array<RenderNode>;
            collectRows(getPage().state.getNodes(), rows);
            _rows = rows;
            var focus = getPage().focus;
            if (focus == null || rows.indexOf(focus) < 0) {
                getPage().focus = findButton(rows, 0, 1);
            }
        }

        return _rows as Array<RenderNode>;
    }

    private function collectRows(nodes as Array<RenderNode>?, rows as Array<RenderNode>) as Void {
        if (nodes == null) {
            return;
        }

        for (var i = 0; i < nodes.size(); i++) {
            var node = nodes[i];
            if (node.kind == NodeKind.COMPONENT) {
                collectRows((node.state as ComponentState).getNodes(), rows);
            } else if (node.kind == NodeKind.LIST) {
                collectRows(node.children, rows);
            } else {
                rows.add(node);
            }
        }
    }

    private function moveFocus(step as Number) as Boolean {
        var rows = getRows();
        var focus = getPage().focus;
        if (focus == null) {
            return false;
        }

        var button = findButton(rows, rows.indexOf(focus) + step, step);
        if (button != null) {
            getPage().focus = button;
            WatchUi.requestUpdate();
        }

        return true;
    }

    private function findButton(rows as Array<RenderNode>, start as Number, step as Number) as RenderNode? {
        for (var i = start; i >= 0 && i < rows.size(); i += step) {
            if (rows[i].kind == NodeKind.BUTTON) {
                return rows[i];
            }
        }

        return null;
    }
}

class HostDelegate extends WatchUi.BehaviorDelegate {
    private var _host as HostView;

    function initialize(host as HostView) {
        BehaviorDelegate.initialize();
        _host = host;
    }

    function onSelect() as Boolean {
        return _host.select();
    }

    function onNextPage() as Boolean {
        return _host.next();
    }

    function onPreviousPage() as Boolean {
        return _host.previous();
    }

    function onBack() as Boolean {
        return _host.goBack();
    }

    function onMenu() as Boolean {
        $.measurement.start();
        return true;
    }
}
