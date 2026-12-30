import Toybox.Lang;

class Item {
    private var _id as Number;
    private var _name as String;
    private var _isDone as Boolean = false;

    function initialize(id as Number, name as String) {
        _id = id;
        _name = name;
    }

    function getId() as Number {
        return _id;
    }

    function getName() as String {
        return _name;
    }

    function getIsDone() as Boolean {
        return _isDone;
    }

    function setIsDone(value as Boolean) as Void {
        _isDone = value;
    }
}
