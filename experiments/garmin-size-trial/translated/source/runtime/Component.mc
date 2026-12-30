import Toybox.Lang;

// ComponentBase
class Component {
    // Weak, because the state owns the component: Monkey C never frees objects that hold each other.
    private var _state as WeakReference? = null;

    function initialize() {
    }

    function attach(state as ComponentState) as Void {
        _state = state.weak();
    }

    function onInitialized() as Void {
    }

    function onInitializedAsync() as Task {
        return Task.getCompletedTask();
    }

    function buildRenderTree(builder as RenderTreeBuilder) as Void {
    }

    function dispose() as Void {
    }

    function stateHasChanged() as Void {
        var state = _state.get() as ComponentState?;
        if (state != null) {
            state.render();
        }
    }

    function invokeAsync(action as Object) as Task {
        action.invoke();
        return Task.getCompletedTask();
    }

    // Renders after the part of the handler that ran at once, and again when the handler is over.
    function handleEventAsync(callback as Object) as Void {
        var task = callback.invoke() as Task?;
        stateHasChanged();
        if (task != null && !task.getIsCompleted()) {
            task.onCompleted(method(:stateHasChanged));
        }
    }
}
