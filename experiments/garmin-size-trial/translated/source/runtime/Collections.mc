import Toybox.Lang;

// List<T>
class ListOf {
    private var _items as Array = [];

    function initialize() {
    }

    function add(item as Object?) as Void {
        _items.add(item);
    }

    function getItem(index as Number) as Object? {
        return _items[index];
    }

    function getCount() as Number {
        return _items.size();
    }
}
