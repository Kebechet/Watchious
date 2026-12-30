import Toybox.Graphics;
import Toybox.Lang;
import Toybox.System;
import Toybox.WatchUi;

// A column of texts and buttons, with the focused button in the middle.
class RowsView extends WatchUi.View {
    private var _focus as Number;

    function initialize(focus as Number) {
        View.initialize();
        _focus = focus;
    }

    function getRowCount() as Number {
        return 0;
    }

    function getRowText(row as Number) as String {
        return "";
    }

    function isButton(row as Number) as Boolean {
        return true;
    }

    function onRowSelected(row as Number) as Void {
    }

    function select() as Boolean {
        onRowSelected(_focus);
        return true;
    }

    function next() as Boolean {
        return moveFocus(1);
    }

    function previous() as Boolean {
        return moveFocus(-1);
    }

    function goBack() as Boolean {
        WatchUi.popView(WatchUi.SLIDE_IMMEDIATE);
        return true;
    }

    function isWorkout() as Boolean {
        return false;
    }

    function onShow() as Void {
        $.measurement.setInput(self);
    }

    function onUpdate(dc as Dc) as Void {
        var start = System.getTimer();
        var width = dc.getWidth();
        var height = dc.getHeight();
        var rowHeight = dc.getFontHeight(Graphics.FONT_SMALL) + 8;
        var rowCount = getRowCount();
        var y = (height - rowCount * rowHeight) / 2;
        if (y < 0) {
            y = (height - rowHeight) / 2 - _focus * rowHeight;
        }

        dc.setColor(Graphics.COLOR_WHITE, Graphics.COLOR_BLACK);
        dc.clear();
        for (var row = 0; row < rowCount; row++) {
            if (y + rowHeight > 0 && y < height) {
                dc.setColor(Graphics.COLOR_WHITE, Graphics.COLOR_TRANSPARENT);
                if (row == _focus) {
                    dc.fillRectangle(0, y, width, rowHeight);
                    dc.setColor(Graphics.COLOR_BLACK, Graphics.COLOR_TRANSPARENT);
                }

                dc.drawText(width / 2, y + rowHeight / 2, Graphics.FONT_SMALL, getRowText(row),
                    Graphics.TEXT_JUSTIFY_CENTER | Graphics.TEXT_JUSTIFY_VCENTER);
            }

            y += rowHeight;
        }

        $.measurement.onDrawn(System.getTimer() - start);
    }

    protected function open(view as RowsView) as Void {
        WatchUi.pushView(view, new RowsDelegate(view), WatchUi.SLIDE_IMMEDIATE);
    }

    private function moveFocus(step as Number) as Boolean {
        for (var row = _focus + step; row >= 0 && row < getRowCount(); row += step) {
            if (isButton(row)) {
                _focus = row;
                WatchUi.requestUpdate();
                break;
            }
        }

        return true;
    }
}

class RowsDelegate extends WatchUi.BehaviorDelegate {
    private var _view as RowsView;

    function initialize(view as RowsView) {
        BehaviorDelegate.initialize();
        _view = view;
    }

    function onSelect() as Boolean {
        return _view.select();
    }

    function onNextPage() as Boolean {
        return _view.next();
    }

    function onPreviousPage() as Boolean {
        return _view.previous();
    }

    function onBack() as Boolean {
        return _view.goBack();
    }

    function onMenu() as Boolean {
        $.measurement.start();
        return true;
    }
}
