import Toybox.Lang;

class RenderTreeBuilder {
    private var _roots as Array<RenderNode> = [];
    private var _open as Array<RenderNode> = [];

    function openControl(sequence as Number, kind as Number) as Void {
        open(new RenderNode(sequence, kind));
    }

    function openComponent(sequence as Number, componentType as Number) as Void {
        var node = new RenderNode(sequence, NodeKind.COMPONENT);
        node.componentType = componentType;
        open(node);
    }

    function setKey(key as Object?) as Void {
        getCurrent().key = key;
    }

    function addContent(content as Object?) as Void {
        if (content != null) {
            var node = getCurrent();
            node.text = node.text + content.toString();
        }
    }

    function addOnClick(receiver as Component, callback as Object) as Void {
        var node = getCurrent();
        node.receiver = receiver;
        node.onClick = callback;
    }

    function close() as Void {
        _open.remove(getCurrent());
    }

    function getNodes() as Array<RenderNode> {
        return _roots;
    }

    private function open(node as RenderNode) as Void {
        if (_open.size() == 0) {
            _roots.add(node);
        } else {
            var parent = getCurrent();
            if (parent.children == null) {
                parent.children = [];
            }

            parent.children.add(node);
        }

        _open.add(node);
    }

    private function getCurrent() as RenderNode {
        return _open[_open.size() - 1];
    }
}
