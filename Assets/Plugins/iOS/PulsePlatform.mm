#import <AVFoundation/AVFoundation.h>
#import <Foundation/Foundation.h>
#import <UIKit/UIKit.h>

extern "C" bool PulseProtectFile(const char *path)
{
    NSString *file = [NSString stringWithUTF8String:path];
    return [[NSFileManager defaultManager]
        setAttributes:@{NSFileProtectionKey: NSFileProtectionCompleteUntilFirstUserAuthentication}
        ofItemAtPath:file error:NULL];
}

extern "C" void PulseAmbientAudio()
{
    [[AVAudioSession sharedInstance] setCategory:AVAudioSessionCategoryAmbient error:NULL];
}

extern "C" void PulseHaptic()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        UIImpactFeedbackGenerator *impact = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
        [impact impactOccurred];
#if !__has_feature(objc_arc)
        [impact release];
#endif
    });
}
