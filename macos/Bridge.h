#import <Foundation/Foundation.h>

NS_ASSUME_NONNULL_BEGIN
// Carbon handles just the registered shortcuts. No keyboard event monitor is used.
typedef void (*KFFunction)(int command, int pid);
int KFInstall(KFFunction callback);
void KFRemove(void);
bool KFShortcutHeld(void);
bool KFTestEvent(int command, bool pressed);
bool KFTestInputSources(void);
void KFRestoreTestSources(void);
NSDictionary<NSString *, NSString *> *KFKeyboardMapping(void);
bool KFPersianActive(void);
bool KFSwitch(bool persian);
bool KFSendPaste(void);
bool KFSwapAppBundles(NSString *current, NSString *incoming);
NS_ASSUME_NONNULL_END
