import Toybox.Lang;

module NodeKind {
    enum {
        LIST,
        LABEL,
        BUTTON,
        COMPONENT
    }
}

// A control or a component that a page has built.
class RenderNode {
    var sequence as Number;
    var kind as Number;
    var key as Object? = null;
    var text as String = "";
    // A Method, or the class of a lambda: both have invoke().
    var onClick as Object? = null;
    // The component that renders itself after the click.
    var receiver as Component? = null;
    // Null for the many nodes that have none, as each array takes memory.
    var children as Array<RenderNode>? = null;
    var componentType as Number? = null;
    // Of a component on the screen.
    var state as ComponentState? = null;

    function initialize(sequence as Number, kind as Number) {
        self.sequence = sequence;
        self.kind = kind;
    }

    function isSameAs(other as RenderNode) as Boolean {
        if (sequence != other.sequence || kind != other.kind) {
            return false;
        }

        return key == null ? other.key == null : key.equals(other.key);
    }
}
