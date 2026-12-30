import Toybox.Lang;
import Toybox.WatchUi;

class ItemsView extends RowsView {
    private var _isDone as Array<Boolean>;
    private var _next as Number = 0;

    function initialize(count as Number) {
        RowsView.initialize(0);
        _isDone = new [count] as Array<Boolean>;
        for (var i = 0; i < count; i++) {
            _isDone[i] = false;
        }
    }

    function getRowCount() as Number {
        return _isDone.size() + 1;
    }

    function getRowText(row as Number) as String {
        if (row == 0) {
            return "Mark next";
        }

        return _isDone[row - 1] ? "Row " + row + ": done" : "Row " + row;
    }

    function onRowSelected(row as Number) as Void {
        if (row > 0) {
            open(new DetailsView(row));
            return;
        }

        _isDone[_next] = !_isDone[_next];
        _next = (_next + 1) % _isDone.size();
        WatchUi.requestUpdate();
    }
}
