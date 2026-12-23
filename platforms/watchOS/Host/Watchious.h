#ifndef WATCHIOUS_H
#define WATCHIOUS_H

#include <stdint.h>

// An exception nothing in the app caught, as text; null in a release build, which shows only a short message.
typedef void (*watchious_text_callback)(const uint8_t *utf8, int32_t length);

// One batch of patches (protocol v3, see Watchious.Core's Protocol/PatchOperation.cs), valid only during the call.
typedef void (*watchious_patches_callback)(const uint8_t *patches, int32_t length);

void watchious_start_runtime(void);

int32_t watchious_start(watchious_patches_callback apply_patches, watchious_text_callback report_error);

int32_t watchious_dispatch(uint64_t event_handler_id, const char *event_name, const char *value);

// The page to open, as its route or a link to it. C# ignores what isn't a page of the app.
void watchious_open_route(const char *route_or_link);

// Once per batch, in order: applied when the UI shows it, or failed, with the reason, when it couldn't be applied.
void watchious_patches_applied(void);

void watchious_patches_failed(const char *error);

#endif
