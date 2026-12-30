import Toybox.Lang;
import Toybox.Sensor;

class HeartRateDto {
    private var _beatsPerMinute as Double;

    function initialize(beatsPerMinute as Double) {
        _beatsPerMinute = beatsPerMinute;
    }

    function getBeatsPerMinute() as Double {
        return _beatsPerMinute;
    }
}

class HeartRateReading {
    private var _heartRate as HeartRateDto;
    private var _isLive as Boolean;

    function initialize(heartRate as HeartRateDto, isLive as Boolean) {
        _heartRate = heartRate;
        _isLive = isLive;
    }

    function getHeartRate() as HeartRateDto {
        return _heartRate;
    }

    function getIsLive() as Boolean {
        return _isLive;
    }
}

class HeartRateService {
    var heartRateReceived as EventOf;

    function initialize() {
        heartRateReceived = new EventOf();
    }

    function start() as Task {
        Sensor.setEnabledSensors([Sensor.SENSOR_HEARTRATE]);
        Sensor.enableSensorEvents(method(:onSensor));
        return Task.getCompletedTask();
    }

    function stop() as Task {
        Sensor.enableSensorEvents(null);
        Sensor.setEnabledSensors([]);
        return Task.getCompletedTask();
    }

    function onSensor(info as Sensor.Info) as Void {
        if (info.heartRate != null) {
            heartRateReceived.raise(self, new HeartRateReading(new HeartRateDto(info.heartRate.toDouble()), true));
        }
    }
}

class HealthService {
    private var _heartRate as HeartRateService;

    function initialize() {
        _heartRate = new HeartRateService();
    }

    function getHeartRate() as HeartRateService {
        return _heartRate;
    }
}
