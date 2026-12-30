import Toybox.Application;
import Toybox.Lang;
import Toybox.WatchUi;

var host as HostView;
var measurement as Measurement;

class TranslatedApp extends Application.AppBase {
    function initialize() {
        AppBase.initialize();
        $.measurement = new Measurement("translated");
        $.host = new HostView();
    }

    function getInitialView() as [Views] or [Views, InputDelegates] {
        $.host.open("/");
        return [$.host, new HostDelegate($.host)];
    }
}
