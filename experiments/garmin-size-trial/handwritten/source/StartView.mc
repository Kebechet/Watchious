import Toybox.Lang;

class StartView extends RowsView {
    private var _rows as Array<String> = ["Counter", "20 rows", "Workout", "100 rows"];

    function initialize() {
        RowsView.initialize(0);
    }

    function getRowCount() as Number {
        return _rows.size();
    }

    function getRowText(row as Number) as String {
        return _rows[row];
    }

    // The watch closes the app.
    function goBack() as Boolean {
        return false;
    }

    function onRowSelected(row as Number) as Void {
        switch (row) {
            case 0:
                open(new CounterView());
                break;
            case 1:
                open(new ItemsView(20));
                break;
            case 2:
                open(new WorkoutView());
                break;
            case 3:
                open(new ItemsView(100));
                break;
        }
    }
}
