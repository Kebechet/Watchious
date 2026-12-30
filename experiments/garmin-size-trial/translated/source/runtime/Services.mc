import Toybox.Lang;

module Services {
    var _navigation as NavigationService? = null;
    var _health as HealthService? = null;
    var _delays as Delays? = null;

    function getNavigation() as NavigationService {
        if (_navigation == null) {
            _navigation = new NavigationService();
        }

        return _navigation as NavigationService;
    }

    function getHealth() as HealthService {
        if (_health == null) {
            _health = new HealthService();
        }

        return _health as HealthService;
    }

    function getDelays() as Delays {
        if (_delays == null) {
            _delays = new Delays();
        }

        return _delays as Delays;
    }
}
