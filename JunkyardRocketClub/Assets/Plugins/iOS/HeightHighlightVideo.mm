#import <TargetConditionals.h>
#if TARGET_OS_IOS
#import <UIKit/UIKit.h>
extern UIViewController* UnityGetGLViewController();
#endif
#if TARGET_OS_IOS
extern "C" void JRC_HighlightShare(const char* path){NSString* file=[NSString stringWithUTF8String:path];dispatch_async(dispatch_get_main_queue(),^{
    UIViewController* root=UnityGetGLViewController();while(root.presentedViewController)root=root.presentedViewController;
    UIActivityViewController* share=[[UIActivityViewController alloc] initWithActivityItems:@[[NSURL fileURLWithPath:file]] applicationActivities:nil];
    if(share.popoverPresentationController){share.popoverPresentationController.sourceView=root.view;share.popoverPresentationController.sourceRect=CGRectMake(root.view.bounds.size.width*.5,root.view.bounds.size.height*.5,1,1);}[root presentViewController:share animated:YES completion:nil];
});}
#endif
