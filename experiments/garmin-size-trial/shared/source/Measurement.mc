import Toybox.Lang;
import Toybox.System;
import Toybox.Timer;

// Presses the app's buttons by itself, and logs how long that took and how much memory it needed.
class Measurement {
    private const PRESS_COUNT = 50;
    private const VISIT_COUNT = 100;
    private const LONG_RUN_MINUTES = 30;
    // Between a redraw and the next press.
    private const PAUSE = 100;
    // A press without a redraw is a mistake of the app.
    private const MAXIMUM_WAIT = 5000;

    private var _name as String;
    // The page on the screen, with select(), next(), goBack() and isWorkout(). Null in the empty app.
    private var _input as Object? = null;
    private var _timer as Timer.Timer;
    private var _steps as Array<Array> = [];
    private var _step as Number = 0;
    // How often the step has been done.
    private var _count as Number = 0;
    private var _pressTime as Number? = null;
    private var _times as Array<Number>;
    private var _timeCount as Number = 0;
    private var _buildTime as Number = 0;
    private var _compareTime as Number = 0;
    private var _drawTime as Number = 0;
    private var _peakMemory as Number = 0;
    // Reading the memory takes time too, so it isn't read while presses are timed.
    private var _isTiming as Boolean = false;

    function initialize(name as String) {
        _name = name;
        _timer = new Timer.Timer();
        _times = new [PRESS_COUNT] as Array<Number>;
        for (var i = 0; i < PRESS_COUNT; i++) {
            _times[i] = 0;
        }
    }

    function setInput(input as Object) as Void {
        _input = input;
    }

    // On the workout page: a press every five seconds, for 30 minutes. Elsewhere, from the start page: all pages.
    function start() as Void {
        if (_step < _steps.size()) {
            return;
        }

        _peakMemory = 0;
        logMemory("start");
        if (_input == null) {
            return;
        }

        _step = 0;
        _count = 0;
        if (_input.isWorkout()) {
            _steps = [[:runLong, LONG_RUN_MINUTES * 12, "30 minutes"]];
        } else {
            // The page that needs the most memory is the last one, as a watch may stop the app there.
            _steps = [
                [:open, 1, "counter"],
                [:time, PRESS_COUNT, "counter"],
                [:check, 5, "counter"],
                [:goBack, 1, null],
                [:next, 1, null],
                [:open, 1, "20 rows"],
                [:time, PRESS_COUNT, "20 rows"],
                [:check, 5, "20 rows"],
                [:next, 1, null],
                [:visit, VISIT_COUNT * 2, "details"],
                [:goBack, 1, null],
                [:next, 1, null],
                [:open, 1, "workout"],
                [:time, PRESS_COUNT, "workout"],
                [:check, 5, "workout"],
                [:goBack, 1, null],
                [:next, 1, null],
                [:open, 1, "100 rows"],
                [:time, PRESS_COUNT, "100 rows"],
                [:check, 5, "100 rows"],
                [:goBack, 1, null]
            ];
        }

        restartTimer(PAUSE);
    }

    function onTimer() as Void {
        if (_pressTime != null) {
            log("no redraw in step " + _step);
            _pressTime = null;
            _steps = [];
            return;
        }

        var action = _steps[_step][0] as Symbol;
        _isTiming = action == :time;
        if (action == :open) {
            _peakMemory = 0;
        }

        if (_count == 0 && action == :time) {
            _timeCount = 0;
            _buildTime = 0;
            _compareTime = 0;
            _drawTime = 0;
        }

        _pressTime = System.getTimer();
        restartTimer(MAXIMUM_WAIT);
        if (action == :next) {
            _input.next();
        } else if (action == :goBack || (action == :visit && _count % 2 == 1)) {
            _input.goBack();
        } else {
            _input.select();
        }

        sampleMemory();
    }

    // At the end of each redraw.
    function onDrawn(drawTime as Number) as Void {
        var pressTime = _pressTime;
        if (pressTime == null) {
            return;
        }

        _pressTime = null;
        if (_isTiming) {
            _times[_timeCount] = System.getTimer() - pressTime;
            _timeCount++;
            _drawTime += drawTime;
        }

        sampleMemory();
        _count++;
        logStep();
        if (_count == _steps[_step][1]) {
            _step++;
            _count = 0;
        }

        if (_step < _steps.size()) {
            restartTimer(_steps[_step][0] == :runLong ? 5000 : PAUSE);
        } else {
            _timer.stop();
            _steps = [];
            _step = 0;
            log("over");
        }
    }

    function addRender(buildTime as Number, compareTime as Number) as Void {
        if (_isTiming) {
            _buildTime += buildTime;
            _compareTime += compareTime;
        }
    }

    function sampleMemory() as Void {
        if (_isTiming) {
            return;
        }

        var usedMemory = System.getSystemStats().usedMemory;
        if (usedMemory > _peakMemory) {
            _peakMemory = usedMemory;
        }
    }

    private function logStep() as Void {
        var action = _steps[_step][0] as Symbol;
        var name = _steps[_step][2] as String?;
        var isOver = _count == _steps[_step][1];
        if (action == :time && isOver) {
            sortTimes();
            log(name + ": press " + _times[PRESS_COUNT / 2] + " ms, slowest " + _times[PRESS_COUNT - 1]
                + "; build " + getAverage(_buildTime) + ", compare " + getAverage(_compareTime) + ", draw " + getAverage(_drawTime));
        } else if (action == :check && isOver) {
            logMemory(name as String);
        } else if (action == :visit && (_count == 2 || _count == 20 || isOver)) {
            logMemory(name + " " + _count / 2);
        } else if (action == :runLong && _count % 60 == 0) {
            logMemory(_count / 12 + " minutes");
        }
    }

    private function logMemory(name as String) as Void {
        var stats = System.getSystemStats();
        log(name + ": " + stats.usedMemory + " B, peak " + (_peakMemory > stats.usedMemory ? _peakMemory : stats.usedMemory)
            + ", limit " + stats.totalMemory);
    }

    private function log(text as String) as Void {
        System.println(_name + ", " + text);
    }

    private function getAverage(time as Number) as String {
        return (time.toFloat() / PRESS_COUNT).format("%.1f");
    }

    private function sortTimes() as Void {
        for (var i = 1; i < PRESS_COUNT; i++) {
            var time = _times[i];
            var j = i - 1;
            while (j >= 0 && _times[j] > time) {
                _times[j + 1] = _times[j];
                j--;
            }

            _times[j + 1] = time;
        }
    }

    private function restartTimer(time as Number) as Void {
        _timer.stop();
        _timer.start(method(:onTimer), time, false);
    }
}
