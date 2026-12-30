// The watch app's C# is built by .NET for iOS, whose runtime glue (libxamarin) connects C# to Objective-C and
// so makes Apple's frameworks usable from C#. On an iPhone, its generated main() starts that glue through
// xamarin_main, which then runs the app's managed Main and UIKit. A watch app has neither, so this runs the same
// start-up steps as xamarin_main (dotnet/macios runtime/monotouch-main.m) and stops before Main.
// ⚠️ These are internal functions of .NET for iOS, so a new .NET for iOS version can change them.
// .NET 12 gets a function for a host like this one, which makes the same steps:
// https://github.com/dotnet/macios/pull/27820. check-start-up-functions.sh sets WATCHIOUS_DOTNET_HOST when .NET for iOS has it.
#include <stddef.h>
#include <stdint.h>
#include "Watchious.h"

#ifdef WATCHIOUS_DOTNET_HOST

// DOTNET_HOST_ABI_VERSION and DotNetHostStatusSuccess of .NET for iOS's dotnet_host.h.
static const uint32_t hostAbiVersion = 1;
static const int32_t hostStatusSuccess = 0;

int32_t dotnet_host_initialize(uint32_t abi_version, const char *payload_path);

void watchious_start_runtime(void)
{
    // It has written the reason to the log. Without .NET the first call into C# would crash with a less clear report.
    if (dotnet_host_initialize(hostAbiVersion, NULL) != hostStatusSuccess) {
        __builtin_trap();
    }
}

#else

typedef void (*XamarinCallback)(void);
extern XamarinCallback xamarin_setup;

void xamarin_bridge_setup(void);
void xamarin_initialize_cocoa_threads(void *callback);
void xamarin_vm_initialize(void);
void xamarin_bridge_initialize(void);
void xamarin_initialize(void);

void watchious_start_runtime(void)
{
    xamarin_setup();
    xamarin_bridge_setup();
    xamarin_initialize_cocoa_threads(NULL);
    xamarin_vm_initialize();
    xamarin_bridge_initialize();
    xamarin_initialize();
    // In .NET 10 and 11, xamarin_main also calls xamarin_register_assemblies here. That callback is empty with
    // NativeAOT, which every watch app uses, and .NET 12 removes it: https://github.com/dotnet/macios/pull/27385
}

#endif
