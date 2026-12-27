# Runs on a Wear OS watch: adb shell "sh -s <arguments>" < show-on-watch.sh
#   time                                                           prints the watch's time
#   tile <package> <id or class> <start>                           adds the app's Tile to the watch's Tiles and shows it
#   complication <package> <id or class> <start> <slot> <type>     puts the app's complication on the watch face and shows that
# An id is a WatchiousGlanceCard's or a WatchiousComplication's, and a class the app's own service. The start is the watch's time
# before the app started. It prints what it did, or what the watch has against it, and then it ends with 1.
# The broadcasts: https://developer.android.com/training/wearables/tiles/debug

# Prints the watch's answer, such as: Broadcast completed: result=1, data="Index=[0]"
surface() {
    am broadcast -a com.google.android.wearable.app.DEBUG_SURFACE --es operation "$@" | tail -n 1
}

refuse() {
    answer="${1#*data=\"}"
    echo "${answer%\"}"
    exit 1
}

# What the watch would show before is from the last run, or that there is nothing yet, and it draws a Tile anew only every 20 seconds
# or so. Android lets nobody look into an app that isn't a Debug build.
wait_for_app() {
    file="no_backup/watchious/$1/$id.json"
    run-as "$package" true 2> /dev/null || return
    for _ in $(seq 60); do
        written="$(run-as "$package" stat -c %Y "$file" 2> /dev/null)"
        [ "${written:-0}" -ge "$start" ] && return
        sleep 0.5
    done
    echo "the app hasn't said within 30 seconds what $id shows"
    exit 1
}

main() {
    kind="$1" package="$2" id="$3" start="$4" slot="$5" type="$6"
    if [ "$kind" = time ]; then
        date +%s
        return
    fi
    case "$id" in
        *.*) service="$package/$id" ;;
        *) service="$package/com.kebechet.watchious.glance.$([ "$kind" = tile ] && echo Card || echo Complication)_$id" ;;
    esac

    if [ "$kind" = tile ]; then
        [ "$id" = "${id#*.}" ] && wait_for_app cards
        answer="$(surface add-tile --ecn component "$service")"
        case "$answer" in
            *result=1,*Index=*) ;;
            *) refuse "$answer" ;;
        esac
        index="${answer#*Index=\[}"
        am broadcast -a com.google.android.wearable.app.DEBUG_SYSUI --es operation show-tile --ei index "${index%%]*}" > /dev/null
        echo "the watch shows the Tile $id"
        return
    fi

    [ "$id" = "${id#*.}" ] && wait_for_app complications
    # A watch face in the Watch Face Format may only have an id.
    answer="$(surface current-watchface)"
    case "$answer" in
        *"watch face=["*) face="${answer#*watch face=[}"; set -- --ecn watchface "${face%%]*}" ;;
        *)
            answer="$(surface current-watchfaceid)"
            case "$answer" in
                *"id=["*) face="${answer#*id=[}"; set -- --es watchFaceId "${face%%]*}" ;;
                *) refuse "$answer" ;;
            esac
            ;;
    esac
    # The numbers of ComplicationData.TYPE_...
    case "$type" in
        LongText) number=4 ;;
        RangedValue) number=5 ;;
        Icon) number=6 ;;
        GoalProgress) number=13 ;;
        *) number=3 ;;
    esac
    answer="$(surface set-complication --ecn component "$service" "$@" --ei slot "$slot" --ei type "$number")"
    case "$answer" in
        *result=1,*) ;;
        *) refuse "$answer" ;;
    esac
    input keyevent KEYCODE_HOME
    echo "the complication $id is in the slot $slot of the watch face ${face%%]*}"
}

# The commands must not read the rest of this file.
main "$@" < /dev/null; exit $?
