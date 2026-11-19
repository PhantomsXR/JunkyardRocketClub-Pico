#import <Photos/Photos.h>
#import <Foundation/Foundation.h>
extern "C" void UnitySendMessage(const char* object,const char* method,const char* message);
static void XROBSPhotoReply(NSString* object,NSString* request,NSString* status,NSString* detail){
    NSDictionary* result=@{@"request":request,@"status":status,@"detail":detail?:@""};
    NSData* json=[NSJSONSerialization dataWithJSONObject:result options:0 error:nil];
    NSString* message=[[NSString alloc] initWithData:json encoding:NSUTF8StringEncoding];
    dispatch_async(dispatch_get_main_queue(),^{UnitySendMessage(object.UTF8String,"OnPhotoLibrarySaved",message.UTF8String);});
}
extern "C" void XROBS_SaveToPhotos(const char* path,const char* receiver,const char* requestID){
    NSString* file=[NSString stringWithUTF8String:path];NSString* object=[NSString stringWithUTF8String:receiver];NSString* request=[NSString stringWithUTF8String:requestID];
    if(![[NSFileManager defaultManager] fileExistsAtPath:file]){XROBSPhotoReply(object,request,@"failed",@"导出文件不存在");return;}
    void (^save)(PHAuthorizationStatus)=^(PHAuthorizationStatus status){
        if(status!=PHAuthorizationStatusAuthorized&&status!=PHAuthorizationStatusLimited){XROBSPhotoReply(object,request,@"denied",@"未获相册添加权限");return;}
        NSURL* url=[NSURL fileURLWithPath:file];BOOL video=[file.pathExtension.lowercaseString isEqualToString:@"mp4"];
        [[PHPhotoLibrary sharedPhotoLibrary] performChanges:^{
            if(video)[PHAssetChangeRequest creationRequestForAssetFromVideoAtFileURL:url];
            else [PHAssetChangeRequest creationRequestForAssetFromImageAtFileURL:url];
        } completionHandler:^(BOOL success,NSError* error){XROBSPhotoReply(object,request,success?@"saved":@"failed",error.localizedDescription);}];
    };
    // Only ask to add exports. The game never needs to read a player's existing photos.
    if(@available(iOS 14,*))[PHPhotoLibrary requestAuthorizationForAccessLevel:PHAccessLevelAddOnly handler:save];
    else XROBSPhotoReply(object,request,@"failed",@"保存到相册需要 iOS 14 或更高版本");
}
