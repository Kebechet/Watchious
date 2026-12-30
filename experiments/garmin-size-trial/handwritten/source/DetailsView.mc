import Toybox.Lang;

class DetailsView extends RowsView {
    private var _id as Number;

    function initialize(id as Number) {
        RowsView.initialize(2);
        _id = id;
    }

    function getRowCount() as Number {
        return 3;
    }

    function getRowText(row as Number) as String {
        switch (row) {
            case 0:
                return "Row " + _id;
            case 1:
                return "Details";
            default:
                return "Back";
        }
    }

    function isButton(row as Number) as Boolean {
        return row == 2;
    }

    function onRowSelected(row as Number) as Void {
        goBack();
    }
}
