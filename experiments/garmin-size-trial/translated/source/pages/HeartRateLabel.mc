import Toybox.Lang;

class HeartRateLabel extends Component {
    var Health as HealthService;
    var _beatsPerMinute as Number? = null;

    function initialize() {
        Component.initialize();
        Health = Services.getHealth();
    }

    function buildRenderTree(builder as RenderTreeBuilder) as Void {
        builder.openControl(0, NodeKind.LABEL);
        builder.addContent(_beatsPerMinute != null ? _beatsPerMinute.toString() : "--");
        builder.addContent(" bpm");
        builder.close();
    }

    function onInitializedAsync() as Task {
        return new HeartRateLabel_OnInitializedAsync(self).start();
    }

    function dispose() as Void {
        Health.getHeartRate().heartRateReceived.remove(new DelegateOf(self, :onHeartRate));
        Health.getHeartRate().stop();
    }

    function onHeartRate(sender as Object?, reading as HeartRateReading) as Void {
        invokeAsync(new HeartRateLabel_Lambda1(self, reading));
    }
}

// protected override async Task OnInitializedAsync()
class HeartRateLabel_OnInitializedAsync extends AsyncStateMachine {
    var this_ as HeartRateLabel;

    function initialize(this_ as HeartRateLabel) {
        AsyncStateMachine.initialize();
        self.this_ = this_;
    }

    function moveNext() as Void {
        while (true) {
            switch (state) {
                case 0:
                    this_.Health.getHeartRate().heartRateReceived.add(new DelegateOf(this_, :onHeartRate));
                    state = 1;
                    if (hasToWaitFor(this_.Health.getHeartRate().start())) {
                        return;
                    }

                    break;
                case 1:
                    setResult();
                    return;
            }
        }
    }
}

// () => { _beatsPerMinute = (int)reading.HeartRate.BeatsPerMinute; StateHasChanged(); }
class HeartRateLabel_Lambda1 {
    var this_ as HeartRateLabel;
    var reading as HeartRateReading;

    function initialize(this_ as HeartRateLabel, reading as HeartRateReading) {
        self.this_ = this_;
        self.reading = reading;
    }

    function invoke() as Object? {
        this_._beatsPerMinute = reading.getHeartRate().getBeatsPerMinute().toNumber();
        this_.stateHasChanged();
        return null;
    }
}
