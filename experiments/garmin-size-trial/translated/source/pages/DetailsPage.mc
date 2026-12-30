import Toybox.Lang;

class DetailsPage extends Component {
    var Navigation as NavigationService;
    private var _id as Number = 0;

    function initialize() {
        Component.initialize();
        Navigation = Services.getNavigation();
    }

    function getId() as Number {
        return _id;
    }

    function setId(value as Number) as Void {
        _id = value;
    }

    function buildRenderTree(builder as RenderTreeBuilder) as Void {
        builder.openControl(0, NodeKind.LIST);
        builder.openControl(2, NodeKind.LABEL);
        builder.addContent("Row ");
        builder.addContent(getId());
        builder.close();
        builder.openControl(7, NodeKind.LABEL);
        builder.addContent("Details");
        builder.close();
        builder.openControl(11, NodeKind.BUTTON);
        builder.addContent("Back");
        builder.addOnClick(self, Navigation.method(:goBackAsync));
        builder.close();
        builder.close();
    }
}
