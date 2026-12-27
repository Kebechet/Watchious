# Runs on a Wear OS watch: adb shell "sh -s <arguments>" < show-on-watch.sh
#   time                                                    prints the watch's time
#   tile <package> <name> <start>                           adds the app's Tile to the watch's Tiles and shows it
#   complication <package> <name> <start> <slot> <type>     puts the app's complication on the watch face and shows that
# A name is the id of a WatchiousGlanceCard or a WatchiousComplication, or the class of a service that the app has itself. The start is
# the watch's time before the app started. It prints what it did, or what is against it, and then it ends with 1.
# The broadcasts: https://developer.android.com/training/wearables/tiles/debug

# Prints the watch's answer, such as: Broadcast completed: result=1, data="Index=[0]"
surface() {
    am broadcast -a com.google.android.wearable.app.DEBUG_SURFACE --es operation "$@" | tail -n 1
}

refuse() {
    echo "$1"
    exit 1
}

refuse_with_answer() {
    reason="${answer#*data=\"}"
    refuse "${reason%\"}"
}

# find_service <the action the watch looks for> <what the build puts before an id>
find_service() {
    names=""
    for service in $(cmd package query-services --components -a "$1" | grep "^$package/"); do
        class="${service##*[./]}"
        [ "${class#"$2"}" = "$name" ] && return
        names="$names${names:+, }${class#"$2"}"
    done
    refuse "the app has no $kind with this name${names:+, only $names}"
}

# What the watch would show before is from the last run, or that there is nothing yet, and it draws a Tile anew only every 20 seconds
# or so. Android lets nobody look into an app that isn't a Debug build.
wait_for_app() {
    case "$service" in
        */com.kebechet.watchious.glance.*) ;;
        *) return ;;
    esac
    run-as "$package" true 2> /dev/null || return
    for _ in $(seq 60); do
        written="$(run-as "$package" stat -c %Y "no_backup/watchious/$1/$name.json" 2> /dev/null)"
        [ "${written:-0}" -ge "$start" ] && return
        sleep 0.5
    done
    refuse "the app hasn't said within 30 seconds what $name shows"
}

show_tile() {
    find_service androidx.wear.tiles.action.BIND_TILE_PROVIDER Card_
    wait_for_app cards
    answer="$(surface add-tile --ecn component "$service")"
    case "$answer" in
        *result=1,*Index=*) ;;
        *) refuse_with_answer ;;
    esac
    index="${answer#*Index=\[}"
    am broadcast -a com.google.android.wearable.app.DEBUG_SYSUI --es operation show-tile --ei index "${index%%]*}" > /dev/null
    echo "the watch shows the Tile $name"
}

show_complication() {
    find_service android.support.wearable.complications.ACTION_COMPLICATION_UPDATE_REQUEST Complication_
    wait_for_app complications
    # A watch face in the Watch Face Format can have only an id.
    answer="$(surface current-watchface)"
    case "$answer" in
        *"face=["*) face="${answer#*face=[}"; set -- --ecn watchface "${face%%]*}" ;;
        *)
            answer="$(surface current-watchfaceid)"
            case "$answer" in
                *"face id=["*) face="${answer#*face id=[}"; set -- --es watchFaceId "${face%%]*}" ;;
                *) refuse_with_answer ;;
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
        *) refuse_with_answer ;;
    esac
    input keyevent KEYCODE_HOME
    echo "the watch face ${face%%]*} shows the complication $name in its slot $slot"
}

main() {
    kind="$1" package="$2" name="$3" start="$4" slot="$5" type="$6"
    case "$kind" in
        time) date +%s ;;
        tile) show_tile ;;
        complication) show_complication ;;
    esac
}

# The commands must not read the rest of this file.
main "$@" < /dev/null; exit $?
