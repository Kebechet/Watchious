import Toybox.Application;
import Toybox.Lang;
import Toybox.WatchUi;

// Shows the pages of the app on the phone, whose C# runs there (https://www.nuget.org/packages/Kebechet.Watchious.Garmin).
class WatchiousApp extends Application.AppBase {
    private var _phone as Phone;

    function initialize() {
        AppBase.initialize();
        _phone = new Phone();
    }

    function onStart(state as Dictionary?) as Void {
        _phone.start();
    }

    function onStop(state as Dictionary?) as Void {
        _phone.stop();
    }

    function getInitialView() as [Views] or [Views, InputDelegates] {
        return [new MessageView(WatchUi.loadResource(Rez.Strings.Connecting) as String)];
    }
}
