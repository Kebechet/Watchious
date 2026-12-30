import Toybox.Lang;

class ItemsPage extends Component {
    var Navigation as NavigationService;
    var _items as ListOf;
    var _next as Number = 0;
    private var _count as Number = 0;

    function initialize() {
        Component.initialize();
        Navigation = Services.getNavigation();
        _items = new ListOf();
    }

    function getCount() as Number {
        return _count;
    }

    function setCount(value as Number) as Void {
        _count = value;
    }

    function buildRenderTree(builder as RenderTreeBuilder) as Void {
        builder.openControl(0, NodeKind.LIST);
        builder.openControl(2, NodeKind.BUTTON);
        builder.addContent("Mark next");
        builder.addOnClick(self, method(:markNext));
        builder.close();
        for (var i = 0; i < _items.getCount(); i++) {
            var item = _items.getItem(i) as Item;
            builder.openControl(5, NodeKind.BUTTON);
            builder.addContent(item.getIsDone() ? TextFormat.interpolate([item.getName(), ": done"]) : item.getName());
            builder.addOnClick(self, new ItemsPage_Lambda1(self, item));
            builder.setKey(item.getId());
            builder.close();
        }

        builder.close();
    }

    function onInitialized() as Void {
        for (var id = 1; id <= getCount(); id++) {
            _items.add(new Item(id, TextFormat.interpolate(["Row ", id])));
        }
    }

    function markNext() as Void {
        var item = _items.getItem(_next) as Item;
        item.setIsDone(!item.getIsDone());
        _next = (_next + 1) % _items.getCount();
    }

    function openAsync(item as Item) as Task {
        return Navigation.goToAsync(TextFormat.interpolate(["/details/", item.getId()]));
    }
}

// () => OpenAsync(item)
class ItemsPage_Lambda1 {
    var this_ as ItemsPage;
    var item as Item;

    function initialize(this_ as ItemsPage, item as Item) {
        self.this_ = this_;
        self.item = item;
    }

    function invoke() as Task {
        return this_.openAsync(item);
    }
}
