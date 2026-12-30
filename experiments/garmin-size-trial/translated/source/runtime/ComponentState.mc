import Toybox.Lang;
import Toybox.System;

// A component on the screen, and what it has rendered.
class ComponentState {
    private var _component as Component;
    private var _nodes as Array<RenderNode> = [];
    private var _isDisposed as Boolean = false;

    function initialize(component as Component) {
        _component = component;
    }

    function start() as Void {
        _component.attach(self);
        _component.onInitialized();
        var task = _component.onInitializedAsync();
        render();
        if (!task.getIsCompleted()) {
            task.onCompleted(method(:render));
        }
    }

    function render() as Void {
        if (_isDisposed) {
            return;
        }

        var start = System.getTimer();
        var builder = new RenderTreeBuilder();
        _component.buildRenderTree(builder);
        var built = System.getTimer();
        $.measurement.sampleMemory();
        var isChanged = TreeComparer.update(_nodes, builder.getNodes());
        $.measurement.addRender(built - start, System.getTimer() - built);
        if (isChanged) {
            $.host.onNodesChanged();
        }
    }

    function dispose() as Void {
        _isDisposed = true;
        TreeComparer.disposeNodes(_nodes);
        _component.dispose();
    }

    function getNodes() as Array<RenderNode> {
        return _nodes;
    }
}
