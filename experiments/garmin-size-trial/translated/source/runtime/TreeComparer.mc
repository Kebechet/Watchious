import Toybox.Lang;

module TreeComparer {
    // Brings the nodes on the screen up to date, and tells whether there is something new to draw.
    // Nodes that stay are the same objects afterwards, so a component keeps its state and a button its focus.
    function update(current as Array<RenderNode>, built as Array<RenderNode>) as Boolean {
        var isChanged = false;
        for (var i = 0; i < built.size(); i++) {
            var node = built[i];
            while (i < current.size() && !current[i].isSameAs(node) && !contains(built, i + 1, current[i])) {
                removeNode(current, current[i]);
                isChanged = true;
            }

            if (i < current.size() && current[i].isSameAs(node)) {
                if (updateNode(current[i], node)) {
                    isChanged = true;
                }
            } else {
                insertNode(current, i, node);
                isChanged = true;
            }
        }

        while (current.size() > built.size()) {
            removeNode(current, current[current.size() - 1]);
            isChanged = true;
        }

        return isChanged;
    }

    function disposeNodes(nodes as Array<RenderNode>?) as Void {
        if (nodes == null) {
            return;
        }

        for (var i = 0; i < nodes.size(); i++) {
            var state = nodes[i].state;
            if (state != null) {
                state.dispose();
            }

            disposeNodes(nodes[i].children);
        }
    }

    function updateNode(node as RenderNode, built as RenderNode) as Boolean {
        var isChanged = !node.text.equals(built.text);
        node.text = built.text;
        node.receiver = built.receiver;
        node.onClick = built.onClick;
        if (node.children == null || built.children == null) {
            if (node.children != built.children) {
                disposeNodes(node.children);
                node.children = built.children;
                startAll(node.children);
                isChanged = true;
            }
        } else if (update(node.children, built.children)) {
            isChanged = true;
        }

        return isChanged;
    }

    function insertNode(nodes as Array<RenderNode>, index as Number, node as RenderNode) as Void {
        nodes.add(node);
        for (var i = nodes.size() - 1; i > index; i--) {
            nodes[i] = nodes[i - 1];
        }

        nodes[index] = node;
        startComponents(node);
    }

    function startComponents(node as RenderNode) as Void {
        if (node.kind == NodeKind.COMPONENT) {
            var state = new ComponentState(ComponentTypes.create(node.componentType as Number));
            node.state = state;
            state.start();
        }

        startAll(node.children);
    }

    function startAll(nodes as Array<RenderNode>?) as Void {
        if (nodes == null) {
            return;
        }

        for (var i = 0; i < nodes.size(); i++) {
            startComponents(nodes[i]);
        }
    }

    function removeNode(nodes as Array<RenderNode>, node as RenderNode) as Void {
        disposeNodes([node]);
        nodes.remove(node);
    }

    function contains(nodes as Array<RenderNode>, start as Number, node as RenderNode) as Boolean {
        for (var i = start; i < nodes.size(); i++) {
            if (nodes[i].isSameAs(node)) {
                return true;
            }
        }

        return false;
    }
}
