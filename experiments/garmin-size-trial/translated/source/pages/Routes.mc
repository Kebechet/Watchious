import Toybox.Lang;

// The @page lines of all pages.
module Routes {
    function createPage(route as String) as Component {
        var segments = RouteParser.getSegments(route);
        if (segments.size() == 0) {
            return new StartPage();
        }

        if (segments.size() == 1 && segments[0].equals("counter")) {
            return new CounterPage();
        }

        if (segments.size() == 1 && segments[0].equals("workout")) {
            return new WorkoutPage();
        }

        if (segments.size() == 2 && segments[0].equals("items") && segments[1].toNumber() != null) {
            var page = new ItemsPage();
            page.setCount(segments[1].toNumber() as Number);
            return page;
        }

        if (segments.size() == 2 && segments[0].equals("details") && segments[1].toNumber() != null) {
            var page = new DetailsPage();
            page.setId(segments[1].toNumber() as Number);
            return page;
        }

        throw new Lang.InvalidValueException("No page has the route " + route);
    }
}

// Monkey C has no way to pass a class on, so a tree names a component by its number.
module ComponentTypes {
    enum {
        HEART_RATE_LABEL
    }

    function create(componentType as Number) as Component {
        switch (componentType) {
            case HEART_RATE_LABEL:
                return new HeartRateLabel();
        }

        throw new Lang.InvalidValueException("No such component");
    }
}
