namespace Watchious.Controls;

// The system icons every Watchious app can use, each shown in its platform's own style: an SF Symbol on watchOS and a
// Material icon (Rounded) on Wear OS. Each host maps every value (HostCoverageTests checks it), and the README lists
// both names. The AppleSymbol and MaterialIcon of an Image, a button or a ToolbarItem name any icon of one platform that isn't here.
public enum Icon
{
    Heart,
    Star,
    Bell,
    Home,
    Person,
    Settings,
    Info,
    Warning,
    Search,
    Lock,
    Plus,
    Minus,
    Checkmark,
    Close,
    Edit,
    Delete,
    Refresh,
    Share,
    ChevronLeft,
    ChevronRight,
    ChevronUp,
    ChevronDown,

    // To where the page before this one is, and to where the next one is: left and right, and the other way around in a right-to-left
    // layout. ChevronLeft and ChevronRight point there in every language.
    ChevronBackward,
    ChevronForward,

    Play,
    Pause,
    Stop,
    Microphone,
    Speaker,
    Music,
    Phone,
    Message,
    Location,
    Calendar,
    Clock,
    Timer,
    Alarm,
    Run,
    Walk,
    Bike,
    Swim,
    Dumbbell,
    Flame,
    Bolt,
    Drop,
    Moon,
    Sun,
    Battery,
    Wifi,
    List,
}
