import Toybox.Lang;
import Toybox.System;
import Toybox.Timer;

class Task {
    private var _isCompleted as Boolean = false;
    private var _continuation as Method? = null;

    function initialize() {
    }

    static function getCompletedTask() as Task {
        var task = new Task();
        task.setResult();
        return task;
    }

    static function delay(milliseconds as Number) as Task {
        return Services.getDelays().add(milliseconds);
    }

    function getIsCompleted() as Boolean {
        return _isCompleted;
    }

    function setResult() as Void {
        _isCompleted = true;
        var continuation = _continuation;
        _continuation = null;
        if (continuation != null) {
            continuation.invoke();
        }
    }

    function onCompleted(continuation as Method) as Void {
        _continuation = continuation;
    }
}

// An async method: moveNext() runs it from one await to the next.
class AsyncStateMachine {
    var state as Number = 0;
    private var _task as Task;

    function initialize() {
        _task = new Task();
    }

    function start() as Task {
        moveNext();
        return _task;
    }

    function moveNext() as Void {
    }

    function hasToWaitFor(task as Task) as Boolean {
        if (task.getIsCompleted()) {
            return false;
        }

        task.onCompleted(method(:moveNext));
        return true;
    }

    function setResult() as Void {
        _task.setResult();
    }
}

class Delay {
    var end as Number;
    var task as Task;

    function initialize(end as Number) {
        self.end = end;
        task = new Task();
    }
}

// A watch gives an app only a few timers, so all delays share one.
class Delays {
    private var _timer as Timer.Timer;
    private var _delays as Array<Delay> = [];

    function initialize() {
        _timer = new Timer.Timer();
    }

    function add(milliseconds as Number) as Task {
        var delay = new Delay(System.getTimer() + milliseconds);
        _delays.add(delay);
        startTimer();
        return delay.task;
    }

    function onTimer() as Void {
        var now = System.getTimer();
        var waiting = [] as Array<Delay>;
        var over = [] as Array<Delay>;
        for (var i = 0; i < _delays.size(); i++) {
            if (_delays[i].end <= now) {
                over.add(_delays[i]);
            } else {
                waiting.add(_delays[i]);
            }
        }

        _delays = waiting;
        for (var i = 0; i < over.size(); i++) {
            over[i].task.setResult();
        }

        startTimer();
    }

    private function startTimer() as Void {
        _timer.stop();
        if (_delays.size() == 0) {
            return;
        }

        var end = _delays[0].end;
        for (var i = 1; i < _delays.size(); i++) {
            if (_delays[i].end < end) {
                end = _delays[i].end;
            }
        }

        var time = end - System.getTimer();
        // 50 ms is the shortest time that a timer takes.
        _timer.start(method(:onTimer), time < 50 ? 50 : time, false);
    }
}
