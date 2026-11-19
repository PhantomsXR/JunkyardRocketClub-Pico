#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#import <VideoToolbox/VideoToolbox.h>
#import <CoreVideo/CoreVideo.h>
#include "IUnityGraphics.h"
#include "IUnityGraphicsMetal.h"
#include "api.h"
#include <atomic>
#include <memory>
#include <mutex>
#include <deque>
#include <vector>
#include <string>
#include <cstring>
#include <chrono>
namespace plr {
static int64_t tickNs(){return std::chrono::duration_cast<std::chrono::nanoseconds>(std::chrono::steady_clock::now().time_since_epoch()).count();}
struct Encoded {std::vector<uint8_t> bytes;int64_t pts;uint32_t id;bool key;PlrEncoderTiming timing{};int64_t outputNs=0;};
struct Encoder;
struct Job {std::shared_ptr<Encoder> owner;CVPixelBufferRef pixel=nullptr;CVMetalTextureRef wrapped=nullptr;int64_t pts;uint32_t id;int64_t submittedNs=tickNs(),renderNs=0,encodeNs=0;double gpuCommandMs=0;~Job(){if(wrapped)CFRelease(wrapped);if(pixel)CFRelease(pixel);}};
struct Encoder : std::enable_shared_from_this<Encoder> {
 int width,height,fps;VTCompressionSessionRef session=nullptr;CVPixelBufferPoolRef pool=nullptr;CVMetalTextureCacheRef cache=nullptr;
 id<MTLDevice> device;id<MTLComputePipelineState> pipeline;std::mutex mutex,encodeMutex;std::deque<Encoded> output;std::string error;
 std::atomic<bool> closed{false},forceKey{true},earlyCommit{true};std::atomic<int> gpuJobs{0};bool dropUntilKey=false;
 Encoder(int w,int h,int f):width(w),height(h),fps(f){}
 ~Encoder(){if(session){VTCompressionSessionInvalidate(session);CFRelease(session);}if(pool)CFRelease(pool);if(cache)CFRelease(cache);}
 void fail(const std::string& e){std::lock_guard<std::mutex> l(mutex);if(error.empty())error=e;}
 static void encoded(void*,void* ref,OSStatus status,VTEncodeInfoFlags flags,CMSampleBufferRef sample){
  std::unique_ptr<Job> job(static_cast<Job*>(ref));auto self=job->owner;
  if(self->closed)return;
  if(status||!sample){self->fail("VideoToolbox encode failed: "+std::to_string(status));return;}
  if(flags&kVTEncodeInfo_FrameDropped){self->forceKey=true;return;}
  Encoded frame;frame.pts=job->pts;frame.id=job->id;
  auto attachments=CMSampleBufferGetSampleAttachmentsArray(sample,false);
  frame.key=!attachments||!CFDictionaryContainsKey((CFDictionaryRef)CFArrayGetValueAtIndex(attachments,0),kCMSampleAttachmentKey_NotSync);
  auto format=CMSampleBufferGetFormatDescription(sample);int nalHeader=4;
  auto append=[&](const uint8_t* p,size_t size){frame.bytes.insert(frame.bytes.end(),{0,0,0,1});frame.bytes.insert(frame.bytes.end(),p,p+size);};
  if(frame.key){for(size_t i=0;i<2;i++){const uint8_t* p=nullptr;size_t size=0,count=0;if(CMVideoFormatDescriptionGetH264ParameterSetAtIndex(format,i,&p,&size,&count,&nalHeader)==noErr)append(p,size);}}
  else {const uint8_t* p;size_t size,count;CMVideoFormatDescriptionGetH264ParameterSetAtIndex(format,0,&p,&size,&count,&nalHeader);}
  auto block=CMSampleBufferGetDataBuffer(sample);size_t total=CMBlockBufferGetDataLength(block);std::vector<uint8_t> avcc(total);
  if(CMBlockBufferCopyDataBytes(block,0,total,avcc.data())!=noErr){self->fail("Unable to read encoded access unit");return;}
  for(size_t offset=0;offset<total;){if(nalHeader<1||nalHeader>4||offset+nalHeader>total){self->fail("Invalid AVCC framing");return;}uint32_t size=0;for(int i=0;i<nalHeader;i++)size=(size<<8)|avcc[offset++];if(!size||offset+size>total){self->fail("Invalid AVCC NAL size");return;}append(avcc.data()+offset,size);offset+=size;}
  if(frame.bytes.size()>4*1024*1024){self->fail("Encoded frame exceeds limit");return;}
  std::lock_guard<std::mutex> l(self->mutex);
  if(self->output.size()>=3){self->output.clear();self->dropUntilKey=true;self->forceKey=true;}
  if(self->dropUntilKey&&!frame.key)return;if(frame.key)self->dropUntilKey=false;frame.outputNs=tickNs();frame.timing.gpuPrepareMs=(job->encodeNs-job->submittedNs)/1e6;frame.timing.codecMs=(frame.outputNs-job->encodeNs)/1e6;frame.timing.renderQueueMs=(job->renderNs-job->submittedNs)/1e6;frame.timing.gpuWaitMs=(job->encodeNs-job->renderNs)/1e6;frame.timing.gpuCommandMs=job->gpuCommandMs;self->output.push_back(std::move(frame));
 }
 bool initialize(int bitrate){
  NSDictionary* specification=@{(id)kVTVideoEncoderSpecification_RequireHardwareAcceleratedVideoEncoder:@YES,(id)kVTVideoEncoderSpecification_EnableLowLatencyRateControl:@YES};
  OSStatus status=VTCompressionSessionCreate(nullptr,width,height,kCMVideoCodecType_H264,(__bridge CFDictionaryRef)specification,nullptr,nullptr,encoded,nullptr,&session);
  if(status){fail("Hardware low-delay H.264 unavailable: "+std::to_string(status));return false;}
  auto set=[&](CFStringRef key,CFTypeRef value){return VTSessionSetProperty(session,key,value)==noErr;};
  if(!set(kVTCompressionPropertyKey_RealTime,kCFBooleanTrue)||!set(kVTCompressionPropertyKey_AllowFrameReordering,kCFBooleanFalse)||
     !set(kVTCompressionPropertyKey_ExpectedFrameRate,(__bridge CFNumberRef)@(fps))||!set(kVTCompressionPropertyKey_AverageBitRate,(__bridge CFNumberRef)@(bitrate))||
     !set(kVTCompressionPropertyKey_MaxKeyFrameInterval,(__bridge CFNumberRef)@(fps*2))){fail("Required encoder property rejected");return false;}
  if(VTCompressionSessionPrepareToEncodeFrames(session)){fail("Unable to prepare hardware encoder");return false;}
  NSDictionary* attributes=@{(id)kCVPixelBufferPixelFormatTypeKey:@(kCVPixelFormatType_32BGRA),(id)kCVPixelBufferWidthKey:@(width),(id)kCVPixelBufferHeightKey:@(height),(id)kCVPixelBufferMetalCompatibilityKey:@YES,(id)kCVPixelBufferIOSurfacePropertiesKey:@{}};
  if(CVPixelBufferPoolCreate(nullptr,(__bridge CFDictionaryRef)@{(id)kCVPixelBufferPoolMinimumBufferCountKey:@3},(__bridge CFDictionaryRef)attributes,&pool)){fail("Pixel buffer pool creation failed");return false;}
  return true;
 }
 bool setupMetal(id<MTLDevice> d){
  if(pipeline)return device==d;device=d;NSError* problem=nil;
  NSString* source=@"#include <metal_stdlib>\nusing namespace metal; kernel void copyImage(texture2d<float, access::read> s [[texture(0)]], texture2d<float, access::write> d [[texture(1)]], uint2 p [[thread_position_in_grid]]) { if(p.x<d.get_width()&&p.y<d.get_height()) d.write(s.read(uint2(p.x,s.get_height()-1-p.y)),p); }";
  id<MTLLibrary> library=[d newLibraryWithSource:source options:nil error:&problem];
  if(!library){fail(problem.localizedDescription.UTF8String);return false;}
  pipeline=[d newComputePipelineStateWithFunction:[library newFunctionWithName:@"copyImage"] error:&problem];
  if(!pipeline||CVMetalTextureCacheCreate(nullptr,nullptr,d,nullptr,&cache)){fail("Metal encoder staging initialization failed");return false;}return true;
 }
 void submit(id<MTLTexture> texture,id<MTLCommandBuffer> command,Job* job){
  job->renderNs=tickNs();
  if(closed||!texture||!command||texture.width!=width||texture.height!=height||!setupMetal(texture.device)){delete job;return;}
  NSDictionary* limits=@{(id)kCVPixelBufferPoolAllocationThresholdKey:@3};
  if(CVPixelBufferPoolCreatePixelBufferWithAuxAttributes(nullptr,pool,(__bridge CFDictionaryRef)limits,&job->pixel)!=kCVReturnSuccess){forceKey=true;delete job;return;}
  if(CVMetalTextureCacheCreateTextureFromImage(nullptr,cache,job->pixel,nullptr,MTLPixelFormatBGRA8Unorm,width,height,0,&job->wrapped)){fail("Metal pixel buffer mapping failed");delete job;return;}
  auto compute=[command computeCommandEncoder];[compute setComputePipelineState:pipeline];[compute setTexture:texture atIndex:0];[compute setTexture:CVMetalTextureGetTexture(job->wrapped) atIndex:1];
  [compute dispatchThreads:MTLSizeMake(width,height,1) threadsPerThreadgroup:MTLSizeMake(16,16,1)];[compute endEncoding];gpuJobs++;
  [command addCompletedHandler:^(id<MTLCommandBuffer> done){
   auto self=job->owner;self->gpuJobs--;
   std::lock_guard<std::mutex> lock(self->encodeMutex);
   if(self->closed||done.status==MTLCommandBufferStatusError){if(done.status==MTLCommandBufferStatusError)self->fail("Metal staging command failed");delete job;return;}
   job->gpuCommandMs=(done.GPUEndTime-done.GPUStartTime)*1000;job->encodeNs=tickNs();
   bool key=self->forceKey.exchange(false);NSDictionary* options=key?@{(id)kVTEncodeFrameOptionKey_ForceKeyFrame:@YES}:nil;
   OSStatus status=VTCompressionSessionEncodeFrame(self->session,job->pixel,CMTimeMake(job->pts,1000000),CMTimeMake(1,self->fps),(__bridge CFDictionaryRef)options,job,nullptr);
   if(status){self->fail("Encoder submission failed: "+std::to_string(status));delete job;}
  }];
 }
 void close(){
  if(closed.exchange(true))return;auto self=shared_from_this();
  dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED,0),^{std::lock_guard<std::mutex> l(self->encodeMutex);if(self->session){VTCompressionSessionCompleteFrames(self->session,kCMTimeInvalid);VTCompressionSessionInvalidate(self->session);CFRelease(self->session);self->session=nullptr;}});
 }
};
using Handle=std::shared_ptr<Encoder>;
struct Submission {Job* job;id<MTLTexture> texture;};
static IUnityGraphicsMetalV2* metal=nullptr;
void UNITY_INTERFACE_API render(int event,void* data){if(event!=1||!data)return;std::unique_ptr<Submission> submission(static_cast<Submission*>(data));auto* job=submission->job;if(!metal){job->owner->fail("Unity Metal interface unavailable");delete job;return;}metal->EndCurrentCommandEncoder();auto owner=job->owner;owner->submit(submission->texture,metal->CurrentCommandBuffer(),job);if(owner->earlyCommit)metal->CommitCurrentCommandBuffer();}
}
extern "C" {
PLR void UNITY_INTERFACE_API UnityPluginLoad(IUnityInterfaces* interfaces){plr::metal=interfaces->Get<IUnityGraphicsMetalV2>();}
void* plr_encoder_create(int width,int height,int fps,int bitrate){if(width<256||width>4096||height<256||height>2304||(width&1)||(height&1)||fps<30||fps>90||bitrate<1000000)return nullptr;auto owner=std::make_shared<plr::Encoder>(width,height,fps);if(!owner->initialize(bitrate))return nullptr;return new plr::Handle(owner);}
void plr_encoder_close(void* handle){if(!handle)return;auto* h=static_cast<plr::Handle*>(handle);(*h)->close();delete h;}
void plr_encoder_early_commit(void* handle,int enabled){if(handle)(*static_cast<plr::Handle*>(handle))->earlyCommit=enabled!=0;}
void plr_encoder_keyframe(void* handle){if(handle)(*static_cast<plr::Handle*>(handle))->forceKey=true;}
void* plr_encoder_submission(void* handle,void* texture,int64_t pts,uint32_t frameId){if(!handle||!texture)return nullptr;auto owner=*static_cast<plr::Handle*>(handle);if(owner->closed||owner->gpuJobs>=3)return nullptr;auto job=new plr::Job();job->owner=owner;job->pts=pts;job->id=frameId;return new plr::Submission{job,(__bridge id<MTLTexture>)texture};}
int plr_encoder_read_timed(void* handle,uint8_t* bytes,int capacity,int* length,int64_t* pts,uint32_t* id,int* keyframe,PlrEncoderTiming* timing){if(!handle)return -1;auto owner=*static_cast<plr::Handle*>(handle);std::lock_guard<std::mutex> l(owner->mutex);if(owner->output.empty())return 0;auto& frame=owner->output.front();if(capacity<(int)frame.bytes.size())return -2;*length=(int)frame.bytes.size();*pts=frame.pts;*id=frame.id;*keyframe=frame.key;if(timing){*timing=frame.timing;timing->outputWaitMs=(plr::tickNs()-frame.outputNs)/1e6;}memcpy(bytes,frame.bytes.data(),frame.bytes.size());owner->output.pop_front();return 1;}
int plr_encoder_read(void* handle,uint8_t* bytes,int capacity,int* length,int64_t* pts,uint32_t* id,int* keyframe){return plr_encoder_read_timed(handle,bytes,capacity,length,pts,id,keyframe,nullptr);}
int plr_encoder_error(void* handle,char* text,int capacity){if(!handle||!text||capacity<2)return 0;auto owner=*static_cast<plr::Handle*>(handle);std::lock_guard<std::mutex> l(owner->mutex);if(owner->error.empty())return 0;strlcpy(text,owner->error.c_str(),capacity);return 1;}
void* plr_render_event(){return reinterpret_cast<void*>(plr::render);}
void* plr_decoder_create(int,int,const char*,const uint8_t*,int,const uint8_t*,int,int){return nullptr;}
int plr_decoder_push(void*,const uint8_t*,int,int64_t,int){return -1;}
int plr_decoder_status(void*,uint64_t*,int64_t*,int*,char*,int){return -1;}
int plr_decoder_push_view(void*,const uint8_t*,int,int64_t,int,const float*,uint32_t){return -1;}
void* plr_decoder_submission(void*,int){return nullptr;}
uint64_t plr_decoder_pose_texture(void*){return 0;}
int plr_decoder_stats(void*,PlrDecoderStats*){return -1;}
void plr_decoder_close(void*){}
}
