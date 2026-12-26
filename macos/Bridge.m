#import "Bridge.h"
#import <AppKit/AppKit.h>
#import <Carbon/Carbon.h>
#include <stdio.h>

bool KFSwapAppBundles(NSString *current, NSString *incoming) {
    return renamex_np(current.fileSystemRepresentation, incoming.fileSystemRepresentation, RENAME_SWAP) == 0;
}

static EventHandlerRef handler;
enum { shortcutCount = 3 };
static EventHotKeyRef keys[shortcutCount];
static bool held[shortcutCount];

bool KFShortcutHeld(void) { return held[0] || held[1] || held[2]; }
static KFFunction action;
static const OSType signature = 0x4B466C70; // KFlp

static OSStatus onKey(EventHandlerCallRef handlerRef, EventRef event, void *ctx) {
    EventHotKeyID value;
    OSStatus status = GetEventParameter(event, kEventParamDirectObject, typeEventHotKeyID,
                                        NULL, sizeof(value), NULL, &value);
    if (status != noErr || value.signature != signature || !action ||
        value.id < 1 || value.id > shortcutCount || !keys[value.id - 1]) return eventNotHandledErr;
    int index = value.id - 1;
    if (GetEventKind(event) == kEventHotKeyReleased) {
        held[index] = false;
        return noErr;
    }
    if (held[index]) return noErr;
    held[index] = true;
    if (index > 0 && NSWorkspace.sharedWorkspace.isVoiceOverEnabled) return eventNotHandledErr;
    // Do not start a conversion if Shift is held when Carbon delivers the event.
    if (NSEvent.modifierFlags & NSEventModifierFlagShift) return eventNotHandledErr;
    pid_t pid = NSWorkspace.sharedWorkspace.frontmostApplication.processIdentifier;
    action((int)value.id, (int)pid);
    return noErr;
}

void KFRemove(void) {
    for (int i = 0; i < shortcutCount; i++) {
        held[i] = false;
        if (keys[i]) UnregisterEventHotKey(keys[i]);
        keys[i] = NULL;
    }
    if (handler) RemoveEventHandler(handler);
    handler = NULL;
    action = NULL;
}

int KFInstall(KFFunction callback) {
    EventTypeSpec events[] = {{ kEventClassKeyboard, kEventHotKeyPressed },
                              { kEventClassKeyboard, kEventHotKeyReleased }};
    if (!handler && InstallApplicationEventHandler(&onKey, 2, events, NULL, &handler) != noErr) return 0;
    action = callback;
    const UInt32 codes[shortcutCount] = {kVK_F10, kVK_ANSI_K, kVK_ANSI_J};
    const UInt32 mods[shortcutCount] = {0, controlKey | optionKey, controlKey | optionKey};
    int mask = 0;
    for (int i = 0; i < shortcutCount; i++) {
        // Leave both Control+Option chords to VoiceOver while it is active.
        if (i > 0 && NSWorkspace.sharedWorkspace.isVoiceOverEnabled) {
            if (keys[i]) UnregisterEventHotKey(keys[i]);
            keys[i] = NULL;
            held[i] = false;
            continue;
        }
        if (keys[i]) { mask |= 1 << i; continue; }
        EventHotKeyID idKey = {signature, (UInt32)i+1};
        if (RegisterEventHotKey(codes[i], mods[i], idKey, GetApplicationEventTarget(), 0, &keys[i]) == noErr)
            mask |= 1 << i;
    }
    return mask;
}

#ifdef KEYFLIP_TESTS
bool KFTestEvent(int command, bool pressed) {
    EventRef event = NULL;
    EventHotKeyID value = {signature, (UInt32)command};
    if (CreateEvent(NULL, kEventClassKeyboard, pressed ? kEventHotKeyPressed : kEventHotKeyReleased, GetCurrentEventTime(),
                    kEventAttributeNone, &event) != noErr) return false;
    OSStatus status = SetEventParameter(event, kEventParamDirectObject, typeEventHotKeyID,
                                        sizeof(value), &value);
    if (status == noErr) status = SendEventToEventTarget(event, GetApplicationEventTarget());
    ReleaseEvent(event);
    return status == noErr;
}
#endif

static id property(TISInputSourceRef s, CFStringRef prop) {
    return s ? (__bridge id)TISGetInputSourceProperty(s, prop) : nil;
}

static bool isPersian(TISInputSourceRef source) {
    NSString *code = property(source, kTISPropertyInputSourceID);
    return [code.lowercaseString containsString:@"persian"] ||
           [property(source, kTISPropertyInputSourceLanguages) containsObject:@"fa"];
}

static bool english(TISInputSourceRef source) {
    NSString *code = property(source, kTISPropertyInputSourceID);
    return [code isEqualToString:@"com.apple.keylayout.US"] ||
           [code isEqualToString:@"com.apple.keylayout.ABC"];
}

static id choose(bool persian, bool enabledOnly) {
    NSDictionary *filter = @{(__bridge NSString *)kTISPropertyInputSourceType:
                              (__bridge NSString *)kTISTypeKeyboardLayout};
    NSArray *sources = CFBridgingRelease(TISCreateInputSourceList((__bridge CFDictionaryRef)filter,
                                                                 !enabledOnly));
    id first = nil;
    for (id source in sources) {
        TISInputSourceRef s = (__bridge TISInputSourceRef)source;
        if (enabledOnly && (![property(s, kTISPropertyInputSourceIsEnabled) boolValue] ||
                            ![property(s, kTISPropertyInputSourceIsSelectCapable) boolValue])) continue;
        if (!(persian ? isPersian(s) : english(s))) continue;
        NSString *code = property(s,kTISPropertyInputSourceID);
        if (!first) first = source;
        if ((persian && [code.lowercaseString containsString:@"standard"]) ||
            (!persian && [code hasSuffix:@".US"])) return source;
    }
    return first;
}

#ifdef KEYFLIP_TESTS
static id savedInput, addedLayout;
bool KFTestInputSources(void) {
    if (!getenv("GITHUB_ACTIONS")) return false;
    savedInput = CFBridgingRelease(TISCopyCurrentKeyboardInputSource());
    if (!choose(true, true)) {
        id source = choose(true, false);
        if (!source || TISEnableInputSource((__bridge TISInputSourceRef)source) != noErr) return false;
        addedLayout = source;
    }
    return KFSwitch(false);
}
void KFRestoreTestSources(void) {
    if (savedInput) TISSelectInputSource((__bridge TISInputSourceRef)savedInput);
    if (addedLayout) TISDisableInputSource((__bridge TISInputSourceRef)addedLayout);
    savedInput = nil;
    addedLayout = nil;
}
#endif

bool KFPersianActive(void) {
    id current = CFBridgingRelease(TISCopyCurrentKeyboardInputSource());
    return isPersian((__bridge TISInputSourceRef)current);
}

bool KFSwitch(bool persian) {
    id current = CFBridgingRelease(TISCopyCurrentKeyboardInputSource());
    if (persian ? isPersian((__bridge TISInputSourceRef)current) :
                  english((__bridge TISInputSourceRef)current)) return true;
    id target = choose(persian, true);
    return target && TISSelectInputSource((__bridge TISInputSourceRef)target) == noErr;
}

NSDictionary<NSString *, NSString *> *KFKeyboardMapping(void) {
    id source = CFBridgingRelease(TISCopyCurrentKeyboardInputSource());
    if (!isPersian((__bridge TISInputSourceRef)source)) source = choose(true, true) ?: choose(true, false);
    NSData *data = property((__bridge TISInputSourceRef)source,kTISPropertyUnicodeKeyLayoutData);
    if (!data.length) return @{};
    const UCKeyboardLayout *layout = data.bytes;
    const UInt16 codes[] = {50,18,19,20,21,23,22,26,28,25,29,27,24,
                            12,13,14,15,17,16,32,34,31,35,33,30,42,
                            0,1,2,3,5,4,38,40,37,41,39,6,7,8,9,11,45,46,43,47,44};
    NSArray<NSString *> *keysUS = @[@"~!@#$%^&*()_+QWERTYUIOP{}|ASDFGHJKL:\"ZXCVBNM<>?",
                                    @"`1234567890-=qwertyuiop[]\\asdfghjkl;'zxcvbnm,./"];
    NSMutableDictionary *out = [NSMutableDictionary dictionary];
    for (int row = 0; row < 2; row++) {
        NSString *us = keysUS[row];
        for (UInt32 i = 0; i < sizeof(codes)/sizeof(codes[0]) && i < us.length; i++) {
            UInt32 state = 0;
            UniChar chars[8];
            UniCharCount n = 0;
            OSStatus status = UCKeyTranslate(layout, codes[i], kUCKeyActionDown,
                row == 0 ? shiftKey >> 8 : 0, LMGetKbdType(), kUCKeyTranslateNoDeadKeysMask,
                &state, 8, &n, chars);
            if (status == noErr && n > 0 && chars[0] >= 0x20)
                out[[us substringWithRange:NSMakeRange(i,1)]] = [NSString stringWithCharacters:chars length:n];
        }
    }
    return out;
}

bool KFSendPaste(void) {
    if (!AXIsProcessTrusted()) return false;
    CGEventRef down = CGEventCreateKeyboardEvent(NULL, kVK_ANSI_V, true);
    CGEventRef up = CGEventCreateKeyboardEvent(NULL, kVK_ANSI_V, false);
    if (down && up) {
        CGEventSetFlags(down, kCGEventFlagMaskCommand);
        CGEventSetFlags(up, kCGEventFlagMaskCommand);
        CGEventPost(kCGHIDEventTap, down);
        CGEventPost(kCGHIDEventTap, up);
    }
    if (down) CFRelease(down);
    if (up) CFRelease(up);
    return down && up;
}
