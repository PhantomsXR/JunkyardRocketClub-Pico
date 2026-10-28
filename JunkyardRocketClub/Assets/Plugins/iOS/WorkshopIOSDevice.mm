#import <UIKit/UIKit.h>
#import <Foundation/Foundation.h>
#import "UnityAppController.h"

extern "C" void JRCGetViewPoints(float* width, float* height)
{
    UIView* view = (UIView*)GetAppController().unityView;
    CGSize size = view ? view.bounds.size : CGSizeZero;
    *width = (float)size.width;
    *height = (float)size.height;
}

extern "C" int JRCGetThermalState()
{
    return (int)NSProcessInfo.processInfo.thermalState;
}

extern "C" void JRCGetContentInsets(float* left, float* top, float* right, float* bottom)
{
    UIView* view = (UIView*)GetAppController().unityView;
    UIEdgeInsets insets = view ? view.safeAreaInsets : UIEdgeInsetsZero;
#if __IPHONE_OS_VERSION_MAX_ALLOWED >= 260000
    if (@available(iOS 26.0, *)) {
        // Include window controls rather than assuming safeAreaInsets covers their corners.
        UIViewLayoutRegion* region = [UIViewLayoutRegion safeAreaLayoutRegionWithCornerAdaptation:UIViewLayoutRegionAdaptivityAxisVertical];
        insets = [view edgeInsetsForLayoutRegion:region];
    }
#endif
    *left = insets.left; *top = insets.top; *right = insets.right; *bottom = insets.bottom;
}

extern "C" int JRCGetReservedRegions(float* rects, int capacity)
{
    int count = 0;
#if __IPHONE_OS_VERSION_MAX_ALLOWED >= 270100
    if (@available(iOS 27.1, *)) {
        UIView* view = (UIView*)GetAppController().unityView;
        for (UIViewReservedRegionKind* kind in @[[UIViewReservedRegionKind divisionRegionKind], [UIViewReservedRegionKind occlusionRegionKind]]) {
            for (UIViewReservedRegion* region in [view reservedRegionsOfKind:kind]) {
                if (!region.active || count >= capacity) continue;
                CGRect frame = CGRectIntersection(view.bounds, region.frame); // Includes Apple's interaction margins.
                if (CGRectIsEmpty(frame) || CGRectIsNull(frame)) continue;
                rects[count*4] = frame.origin.x; rects[count*4+1] = frame.origin.y;
                rects[count*4+2] = frame.size.width; rects[count*4+3] = frame.size.height;
                ++count;
            }
        }
    }
#endif
    return count;
}

extern "C" int JRCGetLowPowerMode()
{
    return NSProcessInfo.processInfo.lowPowerModeEnabled ? 1 : 0;
}
