import Toybox.Lang;

class StartPage extends Component {
    var Navigation as NavigationService;

    function initialize() {
        Component.initialize();
        Navigation = Services.getNavigation();
    }

    function buildRenderTree(builder as RenderTreeBuilder) as Void {
        builder.openControl(0, NodeKind.LIST);
        builder.openControl(2, NodeKind.BUTTON);
        builder.addContent("Counter");
        builder.addOnClick(self, new StartPage_Lambda1(self));
        builder.close();
        builder.openControl(6, NodeKind.BUTTON);
        builder.addContent("20 rows");
        builder.addOnClick(self, new StartPage_Lambda2(self));
        builder.close();
        builder.openControl(10, NodeKind.BUTTON);
        builder.addContent("Workout");
        builder.addOnClick(self, new StartPage_Lambda3(self));
        builder.close();
        builder.openControl(14, NodeKind.BUTTON);
        builder.addContent("100 rows");
        builder.addOnClick(self, new StartPage_Lambda4(self));
        builder.close();
        builder.close();
    }
}

// () => Navigation.GoToAsync("/counter")
class StartPage_Lambda1 {
    var this_ as StartPage;

    function initialize(this_ as StartPage) {
        self.this_ = this_;
    }

    function invoke() as Task {
        return this_.Navigation.goToAsync("/counter");
    }
}

// () => Navigation.GoToAsync("/items/20")
class StartPage_Lambda2 {
    var this_ as StartPage;

    function initialize(this_ as StartPage) {
        self.this_ = this_;
    }

    function invoke() as Task {
        return this_.Navigation.goToAsync("/items/20");
    }
}

// () => Navigation.GoToAsync("/workout")
class StartPage_Lambda3 {
    var this_ as StartPage;

    function initialize(this_ as StartPage) {
        self.this_ = this_;
    }

    function invoke() as Task {
        return this_.Navigation.goToAsync("/workout");
    }
}

// () => Navigation.GoToAsync("/items/100")
class StartPage_Lambda4 {
    var this_ as StartPage;

    function initialize(this_ as StartPage) {
        self.this_ = this_;
    }

    function invoke() as Task {
        return this_.Navigation.goToAsync("/items/100");
    }
}
