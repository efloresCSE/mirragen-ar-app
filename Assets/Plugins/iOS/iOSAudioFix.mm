#import <AVFoundation/AVFoundation.h>

extern "C"
{
    void ForceiOSAudioPlayback()
    {
        AVAudioSession* session = [AVAudioSession sharedInstance];
        [session setCategory:AVAudioSessionCategoryPlayback error:nil];
        [session setActive:YES error:nil];
    }
}
