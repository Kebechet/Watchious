import Toybox.Application;
import Toybox.Communications;
import Toybox.Cryptography;
import Toybox.Lang;
import Toybox.StringUtil;
import Toybox.Timer;
import Toybox.WatchUi;

// Asks the phone what to show. The phone answers when that changes, or after some seconds without a change, and is then asked again.
class Phone {
    // As in GarminServer. Garmin's app on the phone sends the request, so this is the phone itself. Only that address works without
    // HTTPS: https://developer.garmin.com/connect-iq/core-topics/https/
    private const URL = "http://127.0.0.1:47216/watchious/";
    private const RETRY_MILLISECONDS = 2000;

    private var _key as String;
    private var _screen as Screen;
    private var _timer as Timer.Timer;
    // Of the screen that the watch shows. With 0 the phone answers with the whole screen at once.
    private var _version as Number = 0;
    private var _selections as Array<String> = [] as Array<String>;
    private var _selected as String? = null;
    private var _question as Question? = null;
    private var _failures as Number = 0;

    function initialize() {
        _key = loadKey();
        _screen = new Screen(self);
        _timer = new Timer.Timer();
    }

    function start() as Void {
        ask();
    }

    function stop() as Void {
        _question = null;
        _timer.stop();
        Communications.cancelAllRequests();
    }

    // One after the other, as each can change what the next one does.
    function select(id as String) as Void {
        _selections.add(id);
        if (_selected == null) {
            ask();
        }
    }

    function ask() as Void {
        _timer.stop();
        Communications.cancelAllRequests();
        var question = { "version" => _version };
        _selected = null;
        if (_selections.size() > 0) {
            _selected = _selections[0];
            _selections = _selections.slice(1, null);
            question["select"] = _selected;
        }

        var current = new Question(self);
        _question = current;
        Communications.makeWebRequest(URL, question, {
            :method => Communications.HTTP_REQUEST_METHOD_POST,
            :headers => {
                "Content-Type" => Communications.REQUEST_CONTENT_TYPE_JSON,
                "Authorization" => _key
            },
            :responseType => Communications.HTTP_RESPONSE_CONTENT_TYPE_JSON
        }, current.method(:onAnswer));
    }

    function onAnswer(question as Question, status as Number, answer as Dictionary or String or Null) as Void {
        // Cancelled, for another question.
        if (question != _question) {
            return;
        }

        if (status != 200 || !(answer instanceof Dictionary)) {
            onFailure(status);
            return;
        }

        _failures = 0;
        var code = answer["code"];
        if (code != null) {
            _version = 0;
            _screen.showMessage((WatchUi.loadResource(Rez.Strings.Pairing) as String) + " " + code, false);
            retry();
            return;
        }

        if (answer["rows"] != null) {
            _version = answer["version"] as Number;
            _screen.show(answer);
        } else if (_selected != null) {
            _screen.undoSelection();
        }

        ask();
    }

    private function onFailure(status as Number) as Void {
        _failures++;
        var wentBack = "back".equals(_selected);
        // Not sent again, as the phone may have done it already.
        _selections = [] as Array<String>;
        _selected = null;
        _version = 0;
        if (status == Communications.NETWORK_RESPONSE_TOO_LARGE || status == Communications.NETWORK_RESPONSE_OUT_OF_MEMORY) {
            // Still too long after going back: then there is no page before it.
            _screen.showMessage(WatchUi.loadResource(Rez.Strings.TooLong) as String, !wentBack);
        } else if (_failures > 1) {
            // The first one can be a question that was held for too long. The number says what is wrong, for the app's developer.
            _screen.showMessage((WatchUi.loadResource(Rez.Strings.NoPhone) as String) + " (" + status + ")", false);
        }

        retry();
    }

    private function retry() as Void {
        _timer.start(method(:ask), RETRY_MILLISECONDS, false);
    }

    // The phone knows the watch by it, so that no other app on the phone gets the pages.
    private function loadKey() as String {
        var key = Application.Storage.getValue("key");
        if (key == null) {
            key = StringUtil.convertEncodedString(Cryptography.randomBytes(16), {
                :fromRepresentation => StringUtil.REPRESENTATION_BYTE_ARRAY,
                :toRepresentation => StringUtil.REPRESENTATION_STRING_HEX
            });
            Application.Storage.setValue("key", key as String);
        }

        return key as String;
    }
}

// An answer doesn't say which question it belongs to.
class Question {
    private var _phone as Phone;

    function initialize(phone as Phone) {
        _phone = phone;
    }

    function onAnswer(status as Number, answer as Dictionary or String or Null) as Void {
        _phone.onAnswer(self, status, answer);
    }
}
