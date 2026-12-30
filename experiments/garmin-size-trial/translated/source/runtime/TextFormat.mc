import Toybox.Lang;

module TextFormat {
    // $"..."
    function interpolate(parts as Array) as String {
        var text = "";
        for (var i = 0; i < parts.size(); i++) {
            if (parts[i] != null) {
                text = text + parts[i].toString();
            }
        }

        return text;
    }

    // ToString("00")
    function formatNumber(value as Number, format as String) as String {
        return value.format("%0" + format.length() + "d");
    }
}
