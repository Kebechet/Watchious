namespace Watchious.Controls;

/// <summary>
/// The system icons every Watchious app can use, each shown in its platform's own style: an SF Symbol on watchOS and a Material
/// icon (Rounded) on Wear OS.
/// </summary>
/// <remarks>
/// The AppleSymbol and MaterialIcon of an Image, a button or a ToolbarItem name any icon of one platform that isn't here.
/// </remarks>
// Each host maps every value (HostCoverageTests checks it), and the README lists both names.
public enum Icon
{
    /// <summary>heart.fill on watchOS, Favorite on Wear OS.</summary>
    Heart,

    /// <summary>star.fill on watchOS, Star on Wear OS.</summary>
    Star,

    /// <summary>bell.fill on watchOS, Notifications on Wear OS.</summary>
    Bell,

    /// <summary>house.fill on watchOS, Home on Wear OS.</summary>
    Home,

    /// <summary>person.fill on watchOS, Person on Wear OS.</summary>
    Person,

    /// <summary>gearshape.fill on watchOS, Settings on Wear OS.</summary>
    Settings,

    /// <summary>info.circle.fill on watchOS, Info on Wear OS.</summary>
    Info,

    /// <summary>exclamationmark.triangle.fill on watchOS, Warning on Wear OS.</summary>
    Warning,

    /// <summary>magnifyingglass on watchOS, Search on Wear OS.</summary>
    Search,

    /// <summary>lock.fill on watchOS, Lock on Wear OS.</summary>
    Lock,

    /// <summary>plus on watchOS, Add on Wear OS.</summary>
    Plus,

    /// <summary>minus on watchOS, Remove on Wear OS.</summary>
    Minus,

    /// <summary>checkmark on watchOS, Check on Wear OS.</summary>
    Checkmark,

    /// <summary>xmark on watchOS, Close on Wear OS.</summary>
    Close,

    /// <summary>pencil on watchOS, Edit on Wear OS.</summary>
    Edit,

    /// <summary>trash.fill on watchOS, Delete on Wear OS.</summary>
    Delete,

    /// <summary>arrow.clockwise on watchOS, Refresh on Wear OS.</summary>
    Refresh,

    /// <summary>square.and.arrow.up on watchOS, Share on Wear OS.</summary>
    Share,

    /// <summary>chevron.left on watchOS, ChevronLeft on Wear OS.</summary>
    ChevronLeft,

    /// <summary>chevron.right on watchOS, ChevronRight on Wear OS.</summary>
    ChevronRight,

    /// <summary>chevron.up on watchOS, KeyboardArrowUp on Wear OS.</summary>
    ChevronUp,

    /// <summary>chevron.down on watchOS, KeyboardArrowDown on Wear OS.</summary>
    ChevronDown,

    /// <summary>
    /// chevron.backward on watchOS, KeyboardArrowLeft on Wear OS: to where the page before this one is, so it points left, and
    /// right in a right-to-left layout.
    /// </summary>
    /// <remarks>ChevronLeft and ChevronRight point there in every language.</remarks>
    ChevronBackward,

    /// <summary>
    /// chevron.forward on watchOS, KeyboardArrowRight on Wear OS: to where the next page is, so it points right, and left in a
    /// right-to-left layout.
    /// </summary>
    ChevronForward,

    /// <summary>play.fill on watchOS, PlayArrow on Wear OS.</summary>
    Play,

    /// <summary>pause.fill on watchOS, Pause on Wear OS.</summary>
    Pause,

    /// <summary>stop.fill on watchOS, Stop on Wear OS.</summary>
    Stop,

    /// <summary>mic.fill on watchOS, Mic on Wear OS.</summary>
    Microphone,

    /// <summary>speaker.wave.2.fill on watchOS, AutoMirrored.VolumeUp on Wear OS.</summary>
    Speaker,

    /// <summary>music.note on watchOS, MusicNote on Wear OS.</summary>
    Music,

    /// <summary>phone.fill on watchOS, Phone on Wear OS.</summary>
    Phone,

    /// <summary>message.fill on watchOS, AutoMirrored.Chat on Wear OS.</summary>
    Message,

    /// <summary>mappin.and.ellipse on watchOS, LocationOn on Wear OS.</summary>
    Location,

    /// <summary>calendar on watchOS, CalendarToday on Wear OS.</summary>
    Calendar,

    /// <summary>clock.fill on watchOS, Schedule on Wear OS.</summary>
    Clock,

    /// <summary>timer on watchOS, Timer on Wear OS.</summary>
    Timer,

    /// <summary>alarm.fill on watchOS, Alarm on Wear OS.</summary>
    Alarm,

    /// <summary>figure.run on watchOS, AutoMirrored.DirectionsRun on Wear OS.</summary>
    Run,

    /// <summary>figure.walk on watchOS, AutoMirrored.DirectionsWalk on Wear OS.</summary>
    Walk,

    /// <summary>figure.outdoor.cycle on watchOS, AutoMirrored.DirectionsBike on Wear OS.</summary>
    Bike,

    /// <summary>figure.pool.swim on watchOS, Pool on Wear OS.</summary>
    Swim,

    /// <summary>dumbbell.fill on watchOS, FitnessCenter on Wear OS.</summary>
    Dumbbell,

    /// <summary>flame.fill on watchOS, LocalFireDepartment on Wear OS.</summary>
    Flame,

    /// <summary>bolt.fill on watchOS, Bolt on Wear OS.</summary>
    Bolt,

    /// <summary>drop.fill on watchOS, WaterDrop on Wear OS.</summary>
    Drop,

    /// <summary>moon.fill on watchOS, Bedtime on Wear OS.</summary>
    Moon,

    /// <summary>sun.max.fill on watchOS, WbSunny on Wear OS.</summary>
    Sun,

    /// <summary>battery.100 on watchOS, BatteryFull on Wear OS.</summary>
    Battery,

    /// <summary>wifi on watchOS, Wifi on Wear OS.</summary>
    Wifi,

    /// <summary>list.bullet on watchOS, AutoMirrored.List on Wear OS.</summary>
    List,
}
