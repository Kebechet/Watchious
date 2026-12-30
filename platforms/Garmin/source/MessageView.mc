import Toybox.Graphics;
import Toybox.Lang;
import Toybox.WatchUi;

class MessageView extends WatchUi.View {
    private var _text as String;
    private var _textArea as TextArea? = null;

    function initialize(text as String) {
        View.initialize();
        _text = text;
    }

    function onLayout(dc as Dc) as Void {
        _textArea = new WatchUi.TextArea({
            :text => _text,
            :color => Graphics.COLOR_WHITE,
            :font => [Graphics.FONT_SMALL, Graphics.FONT_TINY, Graphics.FONT_XTINY],
            :justification => Graphics.TEXT_JUSTIFY_CENTER | Graphics.TEXT_JUSTIFY_VCENTER,
            :locX => WatchUi.LAYOUT_HALIGN_CENTER,
            :locY => WatchUi.LAYOUT_VALIGN_CENTER,
            // The square that fits into a round screen.
            :width => dc.getWidth() * 7 / 10,
            :height => dc.getHeight() * 7 / 10
        });
    }

    function onUpdate(dc as Dc) as Void {
        dc.setColor(Graphics.COLOR_WHITE, Graphics.COLOR_BLACK);
        dc.clear();
        if (_textArea != null) {
            (_textArea as TextArea).draw(dc);
        }
    }
}
