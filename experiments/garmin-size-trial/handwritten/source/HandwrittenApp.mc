import Toybox.Application;
import Toybox.Lang;
import Toybox.WatchUi;

var measurement as Measurement;

class HandwrittenApp extends Application.AppBase {
    function initialize() {
        AppBase.initialize();
        $.measurement = new Measurement("handwritten");
    }

    function getInitialView() as [Views] or [Views, InputDelegates] {
        var view = new StartView();
        return [view, new RowsDelegate(view)];
    }
}
