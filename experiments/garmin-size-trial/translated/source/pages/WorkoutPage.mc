import Toybox.Lang;

class WorkoutPage extends Component {
    var _rest as Number = 0;
    var _set as Number = 1;
    var _isDisposed as Boolean = false;

    function initialize() {
        Component.initialize();
    }

    function buildRenderTree(builder as RenderTreeBuilder) as Void {
        builder.openControl(0, NodeKind.LIST);
        builder.openComponent(2, ComponentTypes.HEART_RATE_LABEL);
        builder.close();
        builder.openControl(4, NodeKind.LABEL);
        builder.addContent("Rest ");
        builder.addContent(_rest / 60);
        builder.addContent(":");
        builder.addContent(TextFormat.formatNumber(_rest % 60, "00"));
        builder.close();
        builder.openControl(11, NodeKind.LABEL);
        builder.addContent("Set ");
        builder.addContent(_set);
        builder.addContent(" of ");
        builder.addContent(5);
        builder.close();
        builder.openControl(18, NodeKind.BUTTON);
        builder.addContent("Complete set");
        builder.addOnClick(self, method(:completeSet));
        builder.close();
        builder.close();
    }

    function onInitializedAsync() as Task {
        return new WorkoutPage_OnInitializedAsync(self).start();
    }

    function dispose() as Void {
        _isDisposed = true;
    }

    function completeSet() as Void {
        _set = _set % 5 + 1;
        _rest = 90;
    }
}

// protected override async Task OnInitializedAsync()
class WorkoutPage_OnInitializedAsync extends AsyncStateMachine {
    var this_ as WorkoutPage;

    function initialize(this_ as WorkoutPage) {
        AsyncStateMachine.initialize();
        self.this_ = this_;
    }

    function moveNext() as Void {
        while (true) {
            switch (state) {
                case 0:
                    if (this_._isDisposed) {
                        setResult();
                        return;
                    }

                    state = 1;
                    if (hasToWaitFor(Task.delay(1000))) {
                        return;
                    }

                    break;
                case 1:
                    if (this_._rest > 0) {
                        this_._rest = this_._rest - 1;
                        this_.stateHasChanged();
                    }

                    state = 0;
                    break;
            }
        }
    }
}
