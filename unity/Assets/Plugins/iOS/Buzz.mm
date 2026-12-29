#import <UIKit/UIKit.h>
// a short tap you can feel. 0 light, 1 medium, 2 heavy, 3 "well done"
extern "C" void RoadBuzz(int kind)
{
    if (kind == 3) { [[UINotificationFeedbackGenerator new] notificationOccurred:UINotificationFeedbackTypeSuccess]; return; }
    UIImpactFeedbackStyle s = kind == 0 ? UIImpactFeedbackStyleLight : kind == 1 ? UIImpactFeedbackStyleMedium : UIImpactFeedbackStyleHeavy;
    [[[UIImpactFeedbackGenerator alloc] initWithStyle:s] impactOccurred];
}
// the build number, for the diary
extern "C" int RoadBuild() { return [[[NSBundle mainBundle] objectForInfoDictionaryKey:@"CFBundleVersion"] intValue]; }
