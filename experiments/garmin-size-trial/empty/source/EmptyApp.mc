import Toybox.Application;
import Toybox.Graphics;
import Toybox.Lang;
import Toybox.System;
import Toybox.WatchUi;

var measurement as Measurement;

class EmptyApp extends Application.AppBase {
    function initialize() {
        AppBase.initialize();
        $.measurement = new Measurement("empty");
    }

    function getInitialView() as [Views] or [Views, InputDelegates] {
        return [new EmptyView(), new EmptyDelegate()];
    }
}

class EmptyView extends WatchUi.View {
    function initialize() {
        View.initialize();
    }

    function onUpdate(dc as Dc) as Void {
        var start = System.getTimer();
        dc.setColor(Graphics.COLOR_WHITE, Graphics.COLOR_BLACK);
        dc.clear();
        dc.drawText(dc.getWidth() / 2, dc.getHeight() / 2, Graphics.FONT_SMALL, "Empty", Graphics.TEXT_JUSTIFY_CENTER | Graphics.TEXT_JUSTIFY_VCENTER);
        $.measurement.onDrawn(System.getTimer() - start);
    }
}

class EmptyDelegate extends WatchUi.BehaviorDelegate {
    function initialize() {
        BehaviorDelegate.initialize();
    }

    function onMenu() as Boolean {
        $.measurement.start();
        return true;
    }
}
