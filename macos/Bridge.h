#import <Foundation/Foundation.h>

NS_ASSUME_NONNULL_BEGIN
// Carbon handles just the registered shortcuts. No keyboard event monitor is used.
typedef void (*KFFunction)(int command, int pid);
int KFInstall(KFFunction callback);
void KFRemove(void);
bool KFTestEvent(int command);
NSDictionary<NSString *, NSString *> *KFKeyboardMapping(void);
bool KFPersianActive(void);
bool KFSwitch(bool persian);
bool KFSendPaste(void);
NS_ASSUME_NONNULL_END
