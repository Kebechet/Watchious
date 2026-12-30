import Toybox.Lang;

class NavigationService {
    function initialize() {
    }

    function goToAsync(route as String) as Task {
        $.host.open(route);
        return Task.getCompletedTask();
    }

    function goBackAsync() as Task {
        $.host.goBack();
        return Task.getCompletedTask();
    }
}

module RouteParser {
    // "/items/20" => ["items", "20"]
    function getSegments(route as String) as Array<String> {
        var segments = [] as Array<String>;
        var rest = route;
        while (rest.length() > 0) {
            var slash = rest.find("/");
            var segment = slash == null ? rest : rest.substring(0, slash);
            if (segment.length() > 0) {
                segments.add(segment);
            }

            rest = slash == null ? "" : rest.substring(slash + 1, rest.length());
        }

        return segments;
    }
}
