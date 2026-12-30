import Toybox.Lang;
import Toybox.Sensor;
import Toybox.Timer;
import Toybox.WatchUi;

class WorkoutView extends RowsView {
    private var _timer as Timer.Timer;
    private var _heartRate as Number? = null;
    private var _rest as Number = 0;
    private var _set as Number = 1;

    function initialize() {
        RowsView.initialize(3);
        _timer = new Timer.Timer();
    }

    function isWorkout() as Boolean {
        return true;
    }

    function onShow() as Void {
        RowsView.onShow();
        Sensor.setEnabledSensors([Sensor.SENSOR_HEARTRATE]);
        Sensor.enableSensorEvents(method(:onSensor));
        _timer.start(method(:onSecond), 1000, true);
    }

    function onHide() as Void {
        _timer.stop();
        Sensor.enableSensorEvents(null);
        Sensor.setEnabledSensors([]);
    }

    function onSensor(info as Sensor.Info) as Void {
        if (info.heartRate != null && info.heartRate != _heartRate) {
            _heartRate = info.heartRate;
            WatchUi.requestUpdate();
        }
    }

    function onSecond() as Void {
        if (_rest > 0) {
            _rest--;
            WatchUi.requestUpdate();
        }
    }

    function getRowCount() as Number {
        return 4;
    }

    function getRowText(row as Number) as String {
        switch (row) {
            case 0:
                return (_heartRate == null ? "--" : _heartRate.toString()) + " bpm";
            case 1:
                return "Rest " + _rest / 60 + ":" + (_rest % 60).format("%02d");
            case 2:
                return "Set " + _set + " of 5";
            default:
                return "Complete set";
        }
    }

    function isButton(row as Number) as Boolean {
        return row == 3;
    }

    function onRowSelected(row as Number) as Void {
        _set = _set % 5 + 1;
        _rest = 90;
        WatchUi.requestUpdate();
    }
}
