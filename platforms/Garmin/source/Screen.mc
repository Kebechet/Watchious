import Toybox.Lang;
import Toybox.System;
import Toybox.WatchUi;

// The page on the watch: always one view, a native menu with the rows that the phone sent, or a text.
class Screen {
    private var _phone as Phone;
    // The phone's last answer with rows.
    private var _screen as Dictionary = {};
    // Null while a text is shown.
    private var _menu as Menu2? = null;
    private var _rowCount as Number = 0;
    // The row whose whole text is shown.
    private var _openRow as Number? = null;
    private var _message as String? = null;
    private var _canGoBack as Boolean = false;

    function initialize(phone as Phone) {
        _phone = phone;
    }

    function show(screen as Dictionary) as Void {
        // The same page with other rows keeps its scroll position.
        var isSamePage = screen["key"].equals(_screen["key"]);
        _screen = screen;
        _canGoBack = screen["back"] == true;
        if (isSamePage && _openRow != null) {
            return;
        }

        if (isSamePage && _menu != null) {
            updateMenu(_menu as Menu2);
        } else {
            openMenu(0);
        }
    }

    function showMessage(text as String, canGoBack as Boolean) as Void {
        _canGoBack = canGoBack;
        if (text.equals(_message)) {
            return;
        }

        _menu = null;
        _openRow = null;
        _message = text;
        WatchUi.switchToView(new MessageView(text), new TextDelegate(self), WatchUi.SLIDE_IMMEDIATE);
    }

    // The menu has turned a switch already, which the page didn't.
    function undoSelection() as Void {
        if (_menu != null) {
            updateMenu(_menu as Menu2);
        }
    }

    function onSelect(item as MenuItem) as Void {
        var index = item.getId() as Number;
        var row = getRows()[index] as Dictionary;
        var id = row["id"];
        if (id != null) {
            _phone.select(id as String);
            return;
        }

        // A menu cuts long texts off.
        _menu = null;
        _openRow = index;
        var detail = row["detail"];
        var text = row["text"] as String;
        WatchUi.switchToView(new MessageView(detail == null ? text : text + "\n" + detail), new TextDelegate(self), WatchUi.SLIDE_LEFT);
    }

    function onBack() as Void {
        if (_openRow != null) {
            openMenu(_openRow as Number);
        } else if (_canGoBack) {
            _phone.select("back");
        } else {
            System.exit();
        }
    }

    private function openMenu(focus as Number) as Void {
        var title = _screen["title"];
        var menu = new WatchUi.Menu2({ :title => title == null ? "" : title as String });
        _menu = menu;
        _openRow = null;
        _message = null;
        _rowCount = 0;
        updateMenu(menu);
        if (focus < _rowCount) {
            menu.setFocus(focus);
        }

        WatchUi.switchToView(menu, new ScreenDelegate(self), WatchUi.SLIDE_IMMEDIATE);
    }

    private function updateMenu(menu as Menu2) as Void {
        var title = _screen["title"];
        menu.setTitle(title == null ? "" : title as String);
        var rows = getRows();
        for (var i = 0; i < rows.size(); i++) {
            var item = createItem(rows[i] as Dictionary, i);
            if (i < _rowCount) {
                menu.updateItem(item, i);
            } else {
                menu.addItem(item);
            }
        }

        for (var i = _rowCount - 1; i >= rows.size(); i--) {
            menu.deleteItem(i);
        }

        _rowCount = rows.size();
        WatchUi.requestUpdate();
    }

    private function createItem(row as Dictionary, index as Number) as MenuItem {
        var text = row["text"] as String;
        var detail = row["detail"] as String?;
        var isOn = row["on"];
        return isOn == null
            ? new WatchUi.MenuItem(text, detail, index, null)
            : new WatchUi.ToggleMenuItem(text, detail, index, isOn as Boolean, null);
    }

    private function getRows() as Array {
        var rows = _screen["rows"] as Array;
        // A menu needs a row to be shown.
        return rows.size() > 0 ? rows : [{ "text" => "" }];
    }
}

class ScreenDelegate extends WatchUi.Menu2InputDelegate {
    private var _screen as Screen;

    function initialize(screen as Screen) {
        Menu2InputDelegate.initialize();
        _screen = screen;
    }

    function onSelect(item as MenuItem) as Void {
        _screen.onSelect(item);
    }

    function onBack() as Void {
        _screen.onBack();
    }
}

class TextDelegate extends WatchUi.BehaviorDelegate {
    private var _screen as Screen;

    function initialize(screen as Screen) {
        BehaviorDelegate.initialize();
        _screen = screen;
    }

    function onBack() as Boolean {
        _screen.onBack();
        return true;
    }
}
