import Toybox.Lang;

class CounterPage extends Component {
    var _count as Number = 0;

    function initialize() {
        Component.initialize();
    }

    function buildRenderTree(builder as RenderTreeBuilder) as Void {
        builder.openControl(0, NodeKind.LIST);
        builder.openControl(2, NodeKind.LABEL);
        builder.addContent("Taps: ");
        builder.addContent(_count);
        builder.close();
        builder.openControl(7, NodeKind.BUTTON);
        builder.addContent("Add");
        builder.addOnClick(self, new CounterPage_Lambda1(self));
        builder.close();
        if (_count >= 10) {
            builder.openControl(10, NodeKind.LABEL);
            builder.addContent("Ten or more");
            builder.close();
        }

        builder.close();
    }
}

// () => _count++
class CounterPage_Lambda1 {
    var this_ as CounterPage;

    function initialize(this_ as CounterPage) {
        self.this_ = this_;
    }

    function invoke() as Object? {
        this_._count = this_._count + 1;
        return null;
    }
}
