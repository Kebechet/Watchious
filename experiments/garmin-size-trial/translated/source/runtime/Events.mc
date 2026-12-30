import Toybox.Lang;

// A method group, such as the OnHeartRate in "HeartRateReceived += OnHeartRate".
class DelegateOf {
    var target as Object;
    var name as Symbol;

    function initialize(target as Object, name as Symbol) {
        self.target = target;
        self.name = name;
    }
}

// An event of a class.
class EventOf {
    private var _handlers as Array<DelegateOf> = [];

    function initialize() {
    }

    function add(handler as DelegateOf) as Void {
        _handlers.add(handler);
    }

    function remove(handler as DelegateOf) as Void {
        for (var i = _handlers.size() - 1; i >= 0; i--) {
            if (_handlers[i].target == handler.target && _handlers[i].name == handler.name) {
                _handlers.remove(_handlers[i]);
                return;
            }
        }
    }

    function raise(sender as Object, value as Object) as Void {
        // A handler may unsubscribe while it runs.
        var handlers = _handlers.slice(0, null);
        for (var i = 0; i < handlers.size(); i++) {
            handlers[i].target.method(handlers[i].name).invoke(sender, value);
        }
    }
}
