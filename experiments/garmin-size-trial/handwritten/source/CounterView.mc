import Toybox.Lang;
import Toybox.WatchUi;

class CounterView extends RowsView {
    private var _count as Number = 0;

    function initialize() {
        RowsView.initialize(1);
    }

    function getRowCount() as Number {
        return _count >= 10 ? 3 : 2;
    }

    function getRowText(row as Number) as String {
        switch (row) {
            case 0:
                return "Taps: " + _count;
            case 1:
                return "Add";
            default:
                return "Ten or more";
        }
    }

    function isButton(row as Number) as Boolean {
        return row == 1;
    }

    function onRowSelected(row as Number) as Void {
        _count++;
        WatchUi.requestUpdate();
    }
}
