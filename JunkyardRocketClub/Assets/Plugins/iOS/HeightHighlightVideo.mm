#import <AVFoundation/AVFoundation.h>
#import <TargetConditionals.h>
#if TARGET_OS_IOS
#import <UIKit/UIKit.h>
#endif
#include <string>
#if TARGET_OS_IOS
extern UIViewController* UnityGetGLViewController();
#endif
// Unity only supplies bounded packets. All AVFoundation work runs on one serial queue;
// video and audio use independent writers, then completed tracks are remuxed.
static std::string jrcBeginError;
@interface JRCHighlightPacket:NSObject
@property(nonatomic,strong) NSData* rgba;
@property(nonatomic,strong) NSData* pcm;
@property(nonatomic) int frame;
@property(nonatomic) int64_t sample;
@property(nonatomic) BOOL videoDone;
@property(nonatomic) BOOL audioDone;
@end
@implementation JRCHighlightPacket
@end
@interface JRCHighlightWriter:NSObject
@property(nonatomic,strong) AVAssetWriter* writer;
@property(nonatomic,strong) AVAssetWriter* audioWriter;
@property(nonatomic,strong) AVAssetExportSession* muxer;
@property(nonatomic,copy) NSString* destination;
@property(nonatomic,copy) NSString* videoPath;
@property(nonatomic,copy) NSString* audioPath;
@property(nonatomic) int finishedWriters;
@property(nonatomic) int videoFrames;
@property(nonatomic) int audioPackets;
@property(nonatomic,strong) AVAssetWriterInput* video;
@property(nonatomic,strong) AVAssetWriterInput* audio;
@property(nonatomic,strong) AVAssetWriterInputPixelBufferAdaptor* pixels;
@property(nonatomic,strong) dispatch_queue_t queue;
@property(nonatomic,strong) NSMutableArray<JRCHighlightPacket*>* videos;
@property(nonatomic,strong) NSMutableArray<JRCHighlightPacket*>* audios;
@property(nonatomic,copy) NSString* error;
@property(nonatomic) int width;
@property(nonatomic) int height;
@property(nonatomic) int frame;
@property(nonatomic) int pending;
@property(nonatomic) int state; // 0 accepting, 1 finishing, 2 complete, -1 failed, -2 cancelled
@property(nonatomic) int64_t samples;
@property(nonatomic) BOOL endRequested;
@property(nonatomic) BOOL completionQueued;
@property(nonatomic) BOOL pumpScheduled;
@property(nonatomic) BOOL videoEnded;
@property(nonatomic) BOOL audioEnded;
@property(nonatomic) CFAbsoluteTime lastProgress;
@end
@implementation JRCHighlightWriter
@end
static void JRCClean(JRCHighlightWriter* h){
    if(h.state<0&&h.destination.length)[[NSFileManager defaultManager] removeItemAtPath:h.destination error:nil];
    for(NSString* path in @[h.videoPath?:@"",h.audioPath?:@""])if(path.length)[[NSFileManager defaultManager] removeItemAtPath:path error:nil];
}
static void JRCFail(JRCHighlightWriter* h,NSString* error){
    @synchronized(h){if(h.state<0||h.state==2)return;h.state=-1;h.error=[NSString stringWithFormat:@"%@ [video=%d, audio=%d, queued=%d, videoStatus=%ld, audioStatus=%ld, %@/%ld]",error?:@"视频编码失败",h.videoFrames,h.audioPackets,h.pending,(long)h.writer.status,(long)h.audioWriter.status,(h.writer.error?:h.audioWriter.error).domain?:@"AVFoundation",(long)(h.writer.error?:h.audioWriter.error).code];}
    [h.writer cancelWriting];[h.audioWriter cancelWriting];[h.muxer cancelExport];h.muxer=nil;[h.videos removeAllObjects];[h.audios removeAllObjects];JRCClean(h);
}
static void JRCDone(JRCHighlightWriter* h,JRCHighlightPacket* p){if(p.videoDone&&p.audioDone){@synchronized(h){h.pending--;}}}
static BOOL JRCVideo(JRCHighlightWriter* h,JRCHighlightPacket* p){
    CVPixelBufferRef buffer=nullptr;
    if(!h.pixels.pixelBufferPool||CVPixelBufferPoolCreatePixelBuffer(kCFAllocatorDefault,h.pixels.pixelBufferPool,&buffer)!=kCVReturnSuccess){JRCFail(h,@"无法分配视频帧");return NO;}
    CVPixelBufferLockBaseAddress(buffer,0);uint8_t* base=(uint8_t*)CVPixelBufferGetBaseAddress(buffer);size_t stride=CVPixelBufferGetBytesPerRow(buffer);const uint8_t* rgba=(const uint8_t*)p.rgba.bytes;
    for(int y=0;y<h.height;y++)for(int x=0;x<h.width;x++){const uint8_t* in=rgba+((h.height-1-y)*h.width+x)*4;uint8_t* out=base+y*stride+x*4;out[0]=in[2];out[1]=in[1];out[2]=in[0];out[3]=255;}
    CVPixelBufferUnlockBaseAddress(buffer,0);BOOL okay=[h.pixels appendPixelBuffer:buffer withPresentationTime:CMTimeMake(p.frame,30)];CVPixelBufferRelease(buffer);
    if(!okay)JRCFail(h,h.writer.error.localizedDescription?:@"写入视频帧失败");else h.videoFrames++;return okay;
}
static BOOL JRCAudio(JRCHighlightWriter* h,JRCHighlightPacket* p){
    int count=(int)p.pcm.length/sizeof(float);AudioStreamBasicDescription asbd={};asbd.mSampleRate=48000;asbd.mFormatID=kAudioFormatLinearPCM;asbd.mFormatFlags=kAudioFormatFlagIsFloat|kAudioFormatFlagIsPacked;asbd.mBytesPerPacket=4;asbd.mFramesPerPacket=1;asbd.mBytesPerFrame=4;asbd.mChannelsPerFrame=1;asbd.mBitsPerChannel=32;
    CMAudioFormatDescriptionRef format=nullptr;CMBlockBufferRef block=nullptr;CMSampleBufferRef sample=nullptr;OSStatus status=CMAudioFormatDescriptionCreate(kCFAllocatorDefault,&asbd,0,nullptr,0,nullptr,nullptr,&format);
    if(status==noErr)status=CMBlockBufferCreateWithMemoryBlock(kCFAllocatorDefault,nullptr,p.pcm.length,kCFAllocatorDefault,nullptr,0,p.pcm.length,0,&block);
    if(status==noErr)status=CMBlockBufferReplaceDataBytes(p.pcm.bytes,block,0,p.pcm.length);
    CMSampleTimingInfo timing={CMTimeMake(1,48000),CMTimeMake(p.sample,48000),kCMTimeInvalid};size_t size=4;
    if(status==noErr)status=CMSampleBufferCreateReady(kCFAllocatorDefault,block,format,count,1,&timing,1,&size,&sample);
    BOOL okay=status==noErr&&[h.audio appendSampleBuffer:sample];if(sample)CFRelease(sample);if(block)CFRelease(block);if(format)CFRelease(format);
    if(!okay)JRCFail(h,h.audioWriter.error.localizedDescription?:@"写入音效失败");else h.audioPackets++;return okay;
}
// Both elementary streams have a single-input writer. Their backpressure is independent.
// Only completed H.264 / AAC tracks are interleaved by the final passthrough export.
static void JRCMux(JRCHighlightWriter* h){
    @synchronized(h){if(h.state!=1)return;}
    AVURLAsset* video=[AVURLAsset URLAssetWithURL:[NSURL fileURLWithPath:h.videoPath] options:nil];
    AVURLAsset* audio=[AVURLAsset URLAssetWithURL:[NSURL fileURLWithPath:h.audioPath] options:nil];
    AVAssetTrack* v=[video tracksWithMediaType:AVMediaTypeVideo].firstObject;
    AVAssetTrack* a=[audio tracksWithMediaType:AVMediaTypeAudio].firstObject;
    if(!v||!a){JRCFail(h,@"编码轨道不完整");return;}
    AVMutableComposition* composition=[AVMutableComposition composition];NSError* error=nil;
    AVMutableCompositionTrack* vt=[composition addMutableTrackWithMediaType:AVMediaTypeVideo preferredTrackID:kCMPersistentTrackID_Invalid];
    AVMutableCompositionTrack* at=[composition addMutableTrackWithMediaType:AVMediaTypeAudio preferredTrackID:kCMPersistentTrackID_Invalid];
    CMTime duration=CMTimeMake(h.frame,30);CMTime audioDuration=CMTimeMinimum(duration,a.timeRange.duration);
    if(![vt insertTimeRange:CMTimeRangeMake(kCMTimeZero,duration) ofTrack:v atTime:kCMTimeZero error:&error]||![at insertTimeRange:CMTimeRangeMake(kCMTimeZero,audioDuration) ofTrack:a atTime:kCMTimeZero error:&error]){JRCFail(h,error.localizedDescription?:@"无法合并音视频轨道");return;}
    vt.preferredTransform=v.preferredTransform;
    h.muxer=[[AVAssetExportSession alloc] initWithAsset:composition presetName:AVAssetExportPresetPassthrough];
    if(!h.muxer||![h.muxer.supportedFileTypes containsObject:AVFileTypeMPEG4]){JRCFail(h,@"设备不支持 MP4 轨道合成");return;}
    h.muxer.outputURL=[NSURL fileURLWithPath:h.destination];h.muxer.outputFileType=AVFileTypeMPEG4;h.muxer.shouldOptimizeForNetworkUse=YES;
    [h.muxer exportAsynchronouslyWithCompletionHandler:^{dispatch_async(h.queue,^{
        @synchronized(h){if(h.state<0){JRCClean(h);return;}}
        if(h.muxer.status==AVAssetExportSessionStatusCompleted){h.muxer=nil;JRCClean(h);@synchronized(h){h.state=2;}}
        else JRCFail(h,h.muxer.error.localizedDescription?:@"MP4 轨道合成失败");
    });}];
}
static void JRCWriterFinished(JRCHighlightWriter* h){
    @synchronized(h){if(h.state<0){JRCClean(h);return;}}
    if(h.writer.status==AVAssetWriterStatusFailed||h.audioWriter.status==AVAssetWriterStatusFailed){JRCFail(h,(h.writer.error?:h.audioWriter.error).localizedDescription?:@"轨道编码失败");return;}
    if(++h.finishedWriters==2)JRCMux(h);
}
static void JRCPump(JRCHighlightWriter* h){@autoreleasepool{
    @synchronized(h){if(h.state!=0)return;}
    if(h.writer.status!=AVAssetWriterStatusWriting||h.audioWriter.status!=AVAssetWriterStatusWriting){JRCFail(h,(h.writer.error?:h.audioWriter.error).localizedDescription?:@"轨道编码已中止");return;}
    BOOL progressed=NO;
    while(h.videos.count&&h.video.readyForMoreMediaData){JRCHighlightPacket* p=h.videos.firstObject;if(!JRCVideo(h,p))return;[h.videos removeObjectAtIndex:0];p.rgba=nil;p.videoDone=YES;JRCDone(h,p);progressed=YES;}
    while(h.audios.count&&h.audio.readyForMoreMediaData){JRCHighlightPacket* p=h.audios.firstObject;if(!JRCAudio(h,p))return;[h.audios removeObjectAtIndex:0];p.pcm=nil;p.audioDone=YES;JRCDone(h,p);progressed=YES;}
    if(progressed)h.lastProgress=CFAbsoluteTimeGetCurrent();
    if(h.endRequested){
        if(!h.videos.count&&!h.videoEnded){[h.video markAsFinished];h.videoEnded=YES;}
        if(!h.audios.count&&!h.audioEnded){[h.audio markAsFinished];h.audioEnded=YES;}
        if(h.videoEnded&&h.audioEnded){
            @synchronized(h){if(h.state!=0)return;h.state=1;}
            [h.writer endSessionAtSourceTime:CMTimeMake(h.frame,30)];[h.audioWriter endSessionAtSourceTime:CMTimeMake(h.samples,48000)];
            [h.writer finishWritingWithCompletionHandler:^{dispatch_async(h.queue,^{JRCWriterFinished(h);});}];
            [h.audioWriter finishWritingWithCompletionHandler:^{dispatch_async(h.queue,^{JRCWriterFinished(h);});}];return;
        }
    }
    if(h.videos.count||h.audios.count){
        if(CFAbsoluteTimeGetCurrent()-h.lastProgress>30){JRCFail(h,@"编码器长时间未接收数据，请重试");return;}
        if(!h.pumpScheduled){h.pumpScheduled=YES;dispatch_after(dispatch_time(DISPATCH_TIME_NOW,10*NSEC_PER_MSEC),h.queue,^{h.pumpScheduled=NO;JRCPump(h);});}
    }
}}
extern "C" const char* JRC_HighlightError(void* handle){
    static thread_local std::string message;if(!handle){message=jrcBeginError;return message.c_str();}
    JRCHighlightWriter* h=(__bridge JRCHighlightWriter*)handle;@synchronized(h){message=(h.error?:@"视频编码失败").UTF8String;}return message.c_str();
}
extern "C" void* JRC_HighlightBegin(const char* path,int width,int height){@autoreleasepool{
    jrcBeginError.clear();NSError* error=nil;JRCHighlightWriter* h=[JRCHighlightWriter new];h.width=width;h.height=height;h.queue=dispatch_queue_create("com.jrc.highlights.encoder",DISPATCH_QUEUE_SERIAL);h.videos=[NSMutableArray new];h.audios=[NSMutableArray new];h.lastProgress=CFAbsoluteTimeGetCurrent();
    h.destination=[NSString stringWithUTF8String:path];h.videoPath=[h.destination stringByAppendingString:@".video.mp4"];h.audioPath=[h.destination stringByAppendingString:@".audio.m4a"];
    for(NSString* output in @[h.destination,h.videoPath,h.audioPath])if([[NSFileManager defaultManager] fileExistsAtPath:output]){jrcBeginError="导出目标已存在";return nullptr;}
    h.writer=[[AVAssetWriter alloc] initWithURL:[NSURL fileURLWithPath:h.videoPath] fileType:AVFileTypeMPEG4 error:&error];
    h.audioWriter=[[AVAssetWriter alloc] initWithURL:[NSURL fileURLWithPath:h.audioPath] fileType:AVFileTypeAppleM4A error:&error];
    if(!h.writer||!h.audioWriter){jrcBeginError=(error.localizedDescription?:@"无法创建视频文件").UTF8String;JRCClean(h);return nullptr;}
    int bitrate=(int)MAX(8000000,MIN(18000000,(double)width*height*30*.24));
    h.video=[AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:@{AVVideoCodecKey:AVVideoCodecTypeH264,AVVideoWidthKey:@(width),AVVideoHeightKey:@(height),AVVideoColorPropertiesKey:@{AVVideoColorPrimariesKey:AVVideoColorPrimaries_ITU_R_709_2,AVVideoTransferFunctionKey:AVVideoTransferFunction_ITU_R_709_2,AVVideoYCbCrMatrixKey:AVVideoYCbCrMatrix_ITU_R_709_2},AVVideoCompressionPropertiesKey:@{AVVideoAverageBitRateKey:@(bitrate),AVVideoExpectedSourceFrameRateKey:@30,AVVideoMaxKeyFrameIntervalKey:@30,AVVideoProfileLevelKey:AVVideoProfileLevelH264HighAutoLevel,AVVideoAllowFrameReorderingKey:@NO}}];h.video.expectsMediaDataInRealTime=YES;
    h.audio=[AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeAudio outputSettings:@{AVFormatIDKey:@(kAudioFormatMPEG4AAC),AVSampleRateKey:@48000,AVNumberOfChannelsKey:@1,AVEncoderBitRateKey:@128000}];h.audio.expectsMediaDataInRealTime=NO;
    BOOL videoSupported=[h.writer canAddInput:h.video],audioSupported=[h.audioWriter canAddInput:h.audio];
    if(!videoSupported||!audioSupported){jrcBeginError=[NSString stringWithFormat:@"设备不支持此视频格式 [video=%d, audio=%d, %dx%d]",videoSupported,audioSupported,width,height].UTF8String;JRCClean(h);return nullptr;}[h.writer addInput:h.video];[h.audioWriter addInput:h.audio];
    h.pixels=[AVAssetWriterInputPixelBufferAdaptor assetWriterInputPixelBufferAdaptorWithAssetWriterInput:h.video sourcePixelBufferAttributes:@{(NSString*)kCVPixelBufferPixelFormatTypeKey:@(kCVPixelFormatType_32BGRA),(NSString*)kCVPixelBufferWidthKey:@(width),(NSString*)kCVPixelBufferHeightKey:@(height)}];
    if(![h.writer startWriting]||![h.audioWriter startWriting]){jrcBeginError=((h.writer.error?:h.audioWriter.error).localizedDescription?:@"无法启动视频编码").UTF8String;[h.writer cancelWriting];[h.audioWriter cancelWriting];JRCClean(h);return nullptr;}[h.writer startSessionAtSourceTime:kCMTimeZero];[h.audioWriter startSessionAtSourceTime:kCMTimeZero];return (__bridge_retained void*)h;
}}
extern "C" int JRC_HighlightStatus(void* handle){if(!handle)return -1;JRCHighlightWriter* h=(__bridge JRCHighlightWriter*)handle;@synchronized(h){return h.state;}}
extern "C" bool JRC_HighlightCanAccept(void* handle){if(!handle)return false;JRCHighlightWriter* h=(__bridge JRCHighlightWriter*)handle;@synchronized(h){return h.state==0&&!h.completionQueued&&h.pending<3;}}
extern "C" int JRC_HighlightTryFrame(void* handle,const uint8_t* rgba,const float* pcm,int count){@autoreleasepool{
    if(!handle||!rgba||!pcm||count<=0)return -1;JRCHighlightWriter* h=(__bridge JRCHighlightWriter*)handle;JRCHighlightPacket* packet=[JRCHighlightPacket new];
    @synchronized(h){if(h.state!=0||h.completionQueued)return -1;if(h.pending>=3)return 0;h.pending++;packet.frame=h.frame++;packet.sample=h.samples;h.samples+=count;}
    packet.rgba=[NSData dataWithBytes:rgba length:(NSUInteger)h.width*h.height*4];packet.pcm=[NSData dataWithBytes:pcm length:count*sizeof(float)];
    dispatch_async(h.queue,^{@synchronized(h){if(h.state<0)return;}[h.videos addObject:packet];[h.audios addObject:packet];JRCPump(h);});return 1;
}}
extern "C" void JRC_HighlightComplete(void* handle){if(!handle)return;JRCHighlightWriter* h=(__bridge JRCHighlightWriter*)handle;@synchronized(h){if(h.state!=0||h.completionQueued)return;h.completionQueued=YES;}dispatch_async(h.queue,^{h.endRequested=YES;JRCPump(h);});}
extern "C" void JRC_HighlightRelease(void* handle){if(!handle)return;JRCHighlightWriter* h=(__bridge_transfer JRCHighlightWriter*)handle;@synchronized(h){if(h.state==2)return;h.state=-2;}dispatch_async(h.queue,^{[h.writer cancelWriting];[h.audioWriter cancelWriting];[h.muxer cancelExport];h.muxer=nil;[h.videos removeAllObjects];[h.audios removeAllObjects];JRCClean(h);});}
#if TARGET_OS_IOS
extern "C" void JRC_HighlightShare(const char* path){NSString* file=[NSString stringWithUTF8String:path];dispatch_async(dispatch_get_main_queue(),^{
    UIViewController* root=UnityGetGLViewController();while(root.presentedViewController)root=root.presentedViewController;
    UIActivityViewController* share=[[UIActivityViewController alloc] initWithActivityItems:@[[NSURL fileURLWithPath:file]] applicationActivities:nil];
    if(share.popoverPresentationController){share.popoverPresentationController.sourceView=root.view;share.popoverPresentationController.sourceRect=CGRectMake(root.view.bounds.size.width*.5,root.view.bounds.size.height*.5,1,1);}[root presentViewController:share animated:YES completion:nil];
});}
#endif
