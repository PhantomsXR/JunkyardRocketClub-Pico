#include "api.h"
#include "IUnityGraphics.h"
#include <jni.h>
#include <android/native_window_jni.h>
#include <android/surface_texture.h>
#include <android/surface_texture_jni.h>
#include <media/NdkMediaCodec.h>
#include <media/NdkMediaFormat.h>
#include <GLES3/gl3.h>
#include <GLES2/gl2ext.h>
#include <atomic>
#include <thread>
#include <mutex>
#include <deque>
#include <vector>
#include <string>
#include <cstring>
#include <chrono>
#include <map>
#include <cmath>
#include <condition_variable>
static JavaVM* jvm=nullptr;
static JNIEnv* env(){JNIEnv* e=nullptr;if(!jvm)return nullptr;if(jvm->GetEnv((void**)&e,JNI_VERSION_1_6)!=JNI_OK)jvm->AttachCurrentThread(&e,nullptr);return e;}
static int64_t nowNs(){return std::chrono::duration_cast<std::chrono::nanoseconds>(std::chrono::steady_clock::now().time_since_epoch()).count();}
struct FramePose {int64_t acceptedNs=0,submittedNs=0,decodedNs=0;float rotation[4]={0,0,0,1};uint32_t origin=0;bool valid=false;};
struct Frame {std::vector<uint8_t> bytes;int64_t pts;bool key;};
struct Output {int32_t index;int64_t pts;bool frame;};
struct Decoder {
 int width,height;bool lowLatency=false;std::string codec,error;std::vector<uint8_t> sps,pps;std::mutex mutex,codecMutex;std::deque<Frame> input;std::map<int64_t,FramePose> poses;std::deque<int32_t> inputSlots;std::deque<Output> outputSlots;std::condition_variable inputChanged,outputChanged;
 std::atomic<bool> closing{false},ready{false},initialized{false},needKey{false};std::atomic<uint64_t> texture{0},poseTexture{0};std::atomic<int64_t> pts{0};std::atomic<int> frames{0};std::atomic<uint64_t> accepted{0},submitted{0},discardedOutputs{0},queueResets{0},latched{0};std::atomic<int64_t> surfacePts{0};double lastQueueMs=0,lastDecodeMs=0,lastRenderWaitMs=0;
 bool codecStopped=false;AMediaCodec* decoder=nullptr;ANativeWindow* window=nullptr;ASurfaceTexture* nativeTexture=nullptr;jobject surfaceTexture=nullptr,surface=nullptr;jmethodID releaseTexture=nullptr,releaseSurface=nullptr;
 int lastRenderFrame=-1;GLuint oes=0,target=0,poseTarget=0,fbo=0,program=0,vao=0;std::thread inputWorker,outputWorker;
 void fail(const std::string& s){std::lock_guard<std::mutex> l(mutex);if(error.empty())error=s;}
 GLuint shader(GLenum type,const char* source){GLuint s=glCreateShader(type);glShaderSource(s,1,&source,nullptr);glCompileShader(s);GLint ok;glGetShaderiv(s,GL_COMPILE_STATUS,&ok);if(!ok){char text[1024];glGetShaderInfoLog(s,sizeof(text),nullptr,text);fail(text);glDeleteShader(s);return 0;}return s;}
 void init(){
  if(closing||ready||initialized.exchange(true))return;auto e=env();if(!e){fail("Android Java VM unavailable");return;}
  GLint old2D,oldOes,initialPbo,initialUnpack;glGetIntegerv(GL_PIXEL_UNPACK_BUFFER_BINDING,&initialPbo);glGetIntegerv(GL_UNPACK_ALIGNMENT,&initialUnpack);glBindBuffer(GL_PIXEL_UNPACK_BUFFER,0);glPixelStorei(GL_UNPACK_ALIGNMENT,4);glGetIntegerv(GL_TEXTURE_BINDING_2D,&old2D);glGetIntegerv(GL_TEXTURE_BINDING_EXTERNAL_OES,&oldOes);
  glGenTextures(1,&oes);glBindTexture(GL_TEXTURE_EXTERNAL_OES,oes);glTexParameteri(GL_TEXTURE_EXTERNAL_OES,GL_TEXTURE_MIN_FILTER,GL_LINEAR);glTexParameteri(GL_TEXTURE_EXTERNAL_OES,GL_TEXTURE_MAG_FILTER,GL_LINEAR);glTexParameteri(GL_TEXTURE_EXTERNAL_OES,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_EXTERNAL_OES,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
  jclass st=e->FindClass("android/graphics/SurfaceTexture"),sc=e->FindClass("android/view/Surface");
  auto localTexture=e->NewObject(st,e->GetMethodID(st,"<init>","(I)V"),(jint)oes);surfaceTexture=e->NewGlobalRef(localTexture);
  auto localSurface=e->NewObject(sc,e->GetMethodID(sc,"<init>","(Landroid/graphics/SurfaceTexture;)V"),localTexture);surface=e->NewGlobalRef(localSurface);
  releaseTexture=e->GetMethodID(st,"release","()V");releaseSurface=e->GetMethodID(sc,"release","()V");
  window=ANativeWindow_fromSurface(e,localSurface);e->DeleteLocalRef(localTexture);e->DeleteLocalRef(localSurface);e->DeleteLocalRef(st);e->DeleteLocalRef(sc);
  if(e->ExceptionCheck()){e->ExceptionClear();fail("SurfaceTexture initialization failed");return;}
  nativeTexture=ASurfaceTexture_fromSurfaceTexture(e,surfaceTexture);if(!nativeTexture){fail("Native SurfaceTexture reference unavailable");return;}
  glGenTextures(1,&target);glBindTexture(GL_TEXTURE_2D,target);glTexStorage2D(GL_TEXTURE_2D,1,GL_RGBA8,width,height);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_LINEAR);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_LINEAR);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
  glGenTextures(1,&poseTarget);glBindTexture(GL_TEXTURE_2D,poseTarget);float initialPose[8]={0,0,0,1,0,0,0,0};glTexImage2D(GL_TEXTURE_2D,0,GL_RGBA32F,2,1,0,GL_RGBA,GL_FLOAT,initialPose);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MIN_FILTER,GL_NEAREST);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_MAG_FILTER,GL_NEAREST);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_S,GL_CLAMP_TO_EDGE);glTexParameteri(GL_TEXTURE_2D,GL_TEXTURE_WRAP_T,GL_CLAMP_TO_EDGE);
  glBindTexture(GL_TEXTURE_2D,old2D);glBindTexture(GL_TEXTURE_EXTERNAL_OES,oldOes);glBindBuffer(GL_PIXEL_UNPACK_BUFFER,initialPbo);glPixelStorei(GL_UNPACK_ALIGNMENT,initialUnpack);glGenFramebuffers(1,&fbo);glGenVertexArrays(1,&vao);
  const char* vs="#version 300 es\nprecision highp float;uniform mat4 transform;out vec2 uv;void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0,1);uv=(transform*vec4(p,0,1)).xy;}";
  const char* fs="#version 300 es\n#extension GL_OES_EGL_image_external_essl3 : require\nprecision highp float;uniform samplerExternalOES image;in vec2 uv;out vec4 color;void main(){color=vec4(texture(image,uv).rgb,1);}";
  GLuint v=shader(GL_VERTEX_SHADER,vs),f=shader(GL_FRAGMENT_SHADER,fs);if(!v||!f)return;
  program=glCreateProgram();glAttachShader(program,v);glAttachShader(program,f);glLinkProgram(program);glDeleteShader(v);glDeleteShader(f);GLint linked;glGetProgramiv(program,GL_LINK_STATUS,&linked);if(!linked){fail("External video shader link failed");return;}
  outputWorker=std::thread([this]{drainOutput();});
  inputWorker=std::thread([this]{if(configure())feedInput();});
  texture=target;poseTexture=poseTarget;ready=true;
 }
 static void onInput(AMediaCodec*,void* context,int32_t index){auto d=static_cast<Decoder*>(context);{std::lock_guard<std::mutex> lock(d->mutex);if(d->closing)return;d->inputSlots.push_back(index);}d->inputChanged.notify_one();}
 static void onOutput(AMediaCodec*,void* context,int32_t index,AMediaCodecBufferInfo* info)
 {
  auto d=static_cast<Decoder*>(context);bool frame=(info->flags&(AMEDIACODEC_BUFFER_FLAG_CODEC_CONFIG|AMEDIACODEC_BUFFER_FLAG_END_OF_STREAM))==0;
  {std::lock_guard<std::mutex> lock(d->mutex);if(d->closing)return;if(frame){d->frames++;auto found=d->poses.find(info->presentationTimeUs);if(found!=d->poses.end())found->second.decodedNs=nowNs();}d->outputSlots.push_back({index,info->presentationTimeUs,frame});}d->outputChanged.notify_one();
 }
 static void onFormat(AMediaCodec*,void* context,AMediaFormat* format){auto d=static_cast<Decoder*>(context);if(d->closing)return;int32_t w=0,h=0;if(AMediaFormat_getInt32(format,AMEDIAFORMAT_KEY_WIDTH,&w)&&AMediaFormat_getInt32(format,AMEDIAFORMAT_KEY_HEIGHT,&h)&&(w!=d->width||h!=d->height))d->fail("Unexpected decoder output size");}
 static void onError(AMediaCodec*,void* context,media_status_t status,int32_t,const char* detail){auto d=static_cast<Decoder*>(context);if(!d->closing)d->fail("MediaCodec asynchronous error "+std::to_string(status)+": "+(detail?detail:"unknown"));}
 bool configure()
 {
  // Codec setup and all compressed input run off the GL/Unity threads.
  std::lock_guard<std::mutex> codecLock(codecMutex);if(closing)return false;
  decoder=AMediaCodec_createCodecByName(codec.c_str());if(!decoder){fail("Hardware decoder creation failed");return false;}
  AMediaCodecOnAsyncNotifyCallback callbacks{onInput,onOutput,onFormat,onError};
  if(AMediaCodec_setAsyncNotifyCallback(decoder,callbacks,this)!=AMEDIA_OK){fail("MediaCodec asynchronous callbacks unavailable");return false;}
  auto format=AMediaFormat_new();AMediaFormat_setString(format,AMEDIAFORMAT_KEY_MIME,"video/avc");AMediaFormat_setInt32(format,AMEDIAFORMAT_KEY_WIDTH,width);AMediaFormat_setInt32(format,AMEDIAFORMAT_KEY_HEIGHT,height);
  AMediaFormat_setInt32(format,AMEDIAFORMAT_KEY_MAX_INPUT_SIZE,4*1024*1024);AMediaFormat_setInt32(format,"priority",0);if(lowLatency)AMediaFormat_setInt32(format,"low-latency",1);
  AMediaFormat_setBuffer(format,"csd-0",sps.data(),sps.size());AMediaFormat_setBuffer(format,"csd-1",pps.data(),pps.size());
  media_status_t status=AMediaCodec_configure(decoder,format,window,nullptr,0);AMediaFormat_delete(format);
  if(status!=AMEDIA_OK||AMediaCodec_start(decoder)!=AMEDIA_OK){fail("MediaCodec Surface configuration failed");return false;}return true;
 }
 void feedInput()
 {
  while(!closing)
  {
   Frame frame;int32_t index;
   {std::unique_lock<std::mutex> lock(mutex);inputChanged.wait(lock,[this]{return closing||(!input.empty()&&!inputSlots.empty());});if(closing)return;frame=std::move(input.front());input.pop_front();index=inputSlots.front();inputSlots.pop_front();}
   std::lock_guard<std::mutex> codecLock(codecMutex);if(closing)return;
   size_t capacity=0;auto buffer=AMediaCodec_getInputBuffer(decoder,index,&capacity);
   if(!buffer||capacity<frame.bytes.size()){fail("Decoder input buffer unavailable or too small");return;}
   memcpy(buffer,frame.bytes.data(),frame.bytes.size());
   {std::lock_guard<std::mutex> lock(mutex);auto found=poses.find(frame.pts);if(found!=poses.end())found->second.submittedNs=nowNs();}
   if(AMediaCodec_queueInputBuffer(decoder,index,0,frame.bytes.size(),frame.pts,0)!=AMEDIA_OK){if(!closing)fail("Decoder input failed");return;}submitted++;
  }
 }
 void drainOutput()
 {
  while(!closing)
  {
   Output output{};bool show=false;
   {
    std::unique_lock<std::mutex> lock(mutex);
    // Only one image may be outstanding in SurfaceTexture. It selects the
    // newest queued image, so submitting another before the GL consumer has
    // latched this one silently skips a perfectly decoded frame.
    outputChanged.wait(lock,[this]{return closing||(!outputSlots.empty()&&(!outputSlots.front().frame||surfacePts.load()<=pts.load()));});
    if(closing)return;
    output=outputSlots.front();outputSlots.pop_front();show=output.frame;
    if(show&&!outputSlots.empty())
    {
     // Preserve short bursts in order. Catch up only when the decoded picture
     // is over 50ms old or the queued capture span exceeds 50ms. Dropping here
     // is safe because these pictures have already been decoded.
     int64_t newest=output.pts;for(const auto& candidate:outputSlots)if(candidate.frame)newest=candidate.pts;
     auto found=poses.find(output.pts);bool stale=found!=poses.end()&&found->second.decodedNs>0&&nowNs()-found->second.decodedNs>50000000;
     if(newest-output.pts>50000||stale)show=false;
    }
   }
   // Release remains independent of the input worker and codec callback.
   auto result=AMediaCodec_releaseOutputBuffer(decoder,output.index,show);
   if(result!=AMEDIA_OK){if(!closing)fail("Decoder output release failed");return;}
   if(show)surfacePts=output.pts;else if(output.frame)discardedOutputs++;
  }
 }
 void draw(){
  if(!ready||closing||surfacePts.load()<=pts.load())return;
  GLint updateActive,updateOes;glGetIntegerv(GL_ACTIVE_TEXTURE,&updateActive);glActiveTexture(GL_TEXTURE0);glGetIntegerv(GL_TEXTURE_BINDING_EXTERNAL_OES,&updateOes);
  int updated=ASurfaceTexture_updateTexImage(nativeTexture);glBindTexture(GL_TEXTURE_EXTERNAL_OES,updateOes);glActiveTexture(updateActive);if(updated!=0){fail("Native SurfaceTexture update failed: "+std::to_string(updated));return;}
  int64_t next=ASurfaceTexture_getTimestamp(nativeTexture)/1000;if(next<=0||next==pts)return;
  float matrix[16];ASurfaceTexture_getTransformMatrix(nativeTexture,matrix);
  GLint oldFbo,oldProgram,oldVao,oldActive,oldOes,viewport[4];glGetIntegerv(GL_DRAW_FRAMEBUFFER_BINDING,&oldFbo);glGetIntegerv(GL_CURRENT_PROGRAM,&oldProgram);glGetIntegerv(GL_VERTEX_ARRAY_BINDING,&oldVao);glGetIntegerv(GL_ACTIVE_TEXTURE,&oldActive);glGetIntegerv(GL_VIEWPORT,viewport);
  GLboolean depth=glIsEnabled(GL_DEPTH_TEST),blend=glIsEnabled(GL_BLEND),cull=glIsEnabled(GL_CULL_FACE),scissor=glIsEnabled(GL_SCISSOR_TEST);GLboolean mask[4];glGetBooleanv(GL_COLOR_WRITEMASK,mask);
  glActiveTexture(GL_TEXTURE0);glGetIntegerv(GL_TEXTURE_BINDING_EXTERNAL_OES,&oldOes);glBindTexture(GL_TEXTURE_EXTERNAL_OES,oes);
  glBindFramebuffer(GL_DRAW_FRAMEBUFFER,fbo);glFramebufferTexture2D(GL_DRAW_FRAMEBUFFER,GL_COLOR_ATTACHMENT0,GL_TEXTURE_2D,target,0);
  if(glCheckFramebufferStatus(GL_DRAW_FRAMEBUFFER)!=GL_FRAMEBUFFER_COMPLETE){fail("Video output framebuffer incomplete");glBindFramebuffer(GL_DRAW_FRAMEBUFFER,oldFbo);glBindTexture(GL_TEXTURE_EXTERNAL_OES,oldOes);glActiveTexture(oldActive);return;}
  glViewport(0,0,width,height);glDisable(GL_DEPTH_TEST);glDisable(GL_BLEND);glDisable(GL_CULL_FACE);glDisable(GL_SCISSOR_TEST);glColorMask(GL_TRUE,GL_TRUE,GL_TRUE,GL_TRUE);glBindVertexArray(vao);glUseProgram(program);glUniform1i(glGetUniformLocation(program,"image"),0);glUniformMatrix4fv(glGetUniformLocation(program,"transform"),1,GL_FALSE,matrix);glDrawArrays(GL_TRIANGLES,0,3);
  FramePose framePose;
  {std::lock_guard<std::mutex> lock(mutex);auto found=poses.find(next);if(found!=poses.end()){framePose=found->second;if(framePose.submittedNs>=framePose.acceptedNs&&framePose.decodedNs>=framePose.submittedNs&&framePose.submittedNs>0){lastQueueMs=(framePose.submittedNs-framePose.acceptedNs)/1e6;lastDecodeMs=(framePose.decodedNs-framePose.submittedNs)/1e6;lastRenderWaitMs=(nowNs()-framePose.decodedNs)/1e6;}}poses.erase(poses.begin(),poses.upper_bound(next));}
  float data[8]={framePose.rotation[0],framePose.rotation[1],framePose.rotation[2],framePose.rotation[3],framePose.valid?1.f:0.f,(float)(framePose.origin&65535),(float)(framePose.origin>>16),0};
  GLint old2D,unpack,pbo;glGetIntegerv(GL_PIXEL_UNPACK_BUFFER_BINDING,&pbo);glBindBuffer(GL_PIXEL_UNPACK_BUFFER,0);glGetIntegerv(GL_TEXTURE_BINDING_2D,&old2D);glGetIntegerv(GL_UNPACK_ALIGNMENT,&unpack);glBindTexture(GL_TEXTURE_2D,poseTarget);glPixelStorei(GL_UNPACK_ALIGNMENT,4);glTexSubImage2D(GL_TEXTURE_2D,0,0,0,2,1,GL_RGBA,GL_FLOAT,data);glBindTexture(GL_TEXTURE_2D,old2D);glPixelStorei(GL_UNPACK_ALIGNMENT,unpack);glBindBuffer(GL_PIXEL_UNPACK_BUFFER,pbo);
  glUseProgram(oldProgram);glBindVertexArray(oldVao);glBindFramebuffer(GL_DRAW_FRAMEBUFFER,oldFbo);glViewport(viewport[0],viewport[1],viewport[2],viewport[3]);glBindTexture(GL_TEXTURE_EXTERNAL_OES,oldOes);glActiveTexture(oldActive);glColorMask(mask[0],mask[1],mask[2],mask[3]);if(depth)glEnable(GL_DEPTH_TEST);if(blend)glEnable(GL_BLEND);if(cull)glEnable(GL_CULL_FACE);if(scissor)glEnable(GL_SCISSOR_TEST);{std::lock_guard<std::mutex> lock(mutex);pts=next;latched++;}outputChanged.notify_one();
 }
 void stop(){{std::lock_guard<std::mutex> lock(mutex);closing=true;}inputChanged.notify_all();outputChanged.notify_all();{std::lock_guard<std::mutex> lock(codecMutex);if(decoder&&!codecStopped){AMediaCodec_stop(decoder);codecStopped=true;}}if(inputWorker.joinable())inputWorker.join();if(outputWorker.joinable())outputWorker.join();}
 void destroy(){stop();if(decoder)AMediaCodec_delete(decoder);if(nativeTexture)ASurfaceTexture_release(nativeTexture);auto e=env();if(e){if(surface){e->CallVoidMethod(surface,releaseSurface);e->DeleteGlobalRef(surface);}if(surfaceTexture){e->CallVoidMethod(surfaceTexture,releaseTexture);e->DeleteGlobalRef(surfaceTexture);}}if(window)ANativeWindow_release(window);if(program)glDeleteProgram(program);if(vao)glDeleteVertexArrays(1,&vao);if(fbo)glDeleteFramebuffers(1,&fbo);if(target)glDeleteTextures(1,&target);if(poseTarget)glDeleteTextures(1,&poseTarget);if(oes)glDeleteTextures(1,&oes);delete this;}
};
struct RenderSubmission {Decoder* decoder;int frame;};
static void UNITY_INTERFACE_API render(int event,void* data){if(!data)return;if(event==4){auto job=static_cast<RenderSubmission*>(data);auto d=job->decoder;int frame=job->frame;delete job;if(d->closing||d->lastRenderFrame==frame)return;d->lastRenderFrame=frame;if(!d->ready)d->init();else d->draw();return;}auto d=static_cast<Decoder*>(data);if(event==2){if(!d->ready)d->init();else d->draw();}else if(event==3)d->destroy();}
extern "C" {
JNIEXPORT jint JNI_OnLoad(JavaVM* vm,void*){jvm=vm;return JNI_VERSION_1_6;}
void* plr_render_event(){return reinterpret_cast<void*>(render);}
void* plr_decoder_create(int w,int h,const char* codec,const uint8_t* sps,int spsBytes,const uint8_t* pps,int ppsBytes,int lowLatency){if(w<256||w>4096||h<256||h>2304||!codec||spsBytes<4||spsBytes>4096||ppsBytes<4||ppsBytes>4096)return nullptr;auto d=new Decoder();d->width=w;d->height=h;d->lowLatency=lowLatency!=0;d->codec=codec;d->sps.assign(sps,sps+spsBytes);d->pps.assign(pps,pps+ppsBytes);return d;}
static int push(void* handle,const uint8_t* data,int size,int64_t pts,int key,const float* rotation,uint32_t origin)
{
 if(!handle||!data||size<4||size>4*1024*1024||pts<0)return -1;auto d=static_cast<Decoder*>(handle);if(d->closing)return -1;
 FramePose pose;if(rotation){float norm=0;for(int i=0;i<4;i++){if(!std::isfinite(rotation[i]))return -1;pose.rotation[i]=rotation[i];norm+=rotation[i]*rotation[i];}if(std::abs(norm-1)>0.01f)return -1;pose.origin=origin;pose.valid=true;}
 // Feed workers may submit a short Wi-Fi burst faster than codec callbacks
 // return input buffers. Preserve that dependency chain within a bounded
 // 100ms capture span instead of forcing an unnecessary IDR recovery.
 std::lock_guard<std::mutex> l(d->mutex);if(d->input.size()>=8||(!d->input.empty()&&pts-d->input.front().pts>100000)){d->input.clear();d->needKey=true;d->queueResets++;}if(d->needKey&&!key)return 0;if(key)d->needKey=false;
 pose.acceptedNs=nowNs();d->poses[pts]=pose;while(d->poses.size()>128)d->poses.erase(d->poses.begin());Frame frame;frame.bytes.assign(data,data+size);frame.pts=pts;frame.key=key;d->input.push_back(std::move(frame));d->accepted++;d->inputChanged.notify_one();return 1;
}
int plr_decoder_push(void* handle,const uint8_t* data,int size,int64_t pts,int key){return push(handle,data,size,pts,key,nullptr,0);}
int plr_decoder_push_view(void* handle,const uint8_t* data,int size,int64_t pts,int key,const float* rotation,uint32_t origin){return push(handle,data,size,pts,key,rotation,origin);}
void* plr_decoder_submission(void* handle,int frame){return handle?new RenderSubmission{static_cast<Decoder*>(handle),frame}:nullptr;}
uint64_t plr_decoder_pose_texture(void* handle){return handle?static_cast<Decoder*>(handle)->poseTexture.load():0;}

int plr_decoder_status(void* handle,uint64_t* texture,int64_t* pts,int* frames,char* error,int capacity){if(!handle)return -1;auto d=static_cast<Decoder*>(handle);*texture=d->texture;*pts=d->pts;*frames=d->frames;std::lock_guard<std::mutex> l(d->mutex);if(!d->error.empty()){if(capacity>0){strncpy(error,d->error.c_str(),capacity-1);error[capacity-1]=0;}return -1;}return d->needKey?2:d->ready?1:0;}
int plr_decoder_stats(void* handle,PlrDecoderStats* stats){if(!handle||!stats)return -1;auto d=static_cast<Decoder*>(handle);std::lock_guard<std::mutex> lock(d->mutex);*stats={d->accepted.load(),d->submitted.load(),(uint64_t)d->frames.load(),d->discardedOutputs.load(),d->queueResets.load(),d->latched.load(),d->lastQueueMs,d->lastDecodeMs,d->lastRenderWaitMs};return 0;}
void plr_decoder_close(void* handle){if(handle){auto d=static_cast<Decoder*>(handle);d->closing=true;if(d->ready)d->stop();}}
void* plr_encoder_create(int,int,int,int){return nullptr;}void plr_encoder_close(void*){}void plr_encoder_early_commit(void*,int){}void plr_encoder_keyframe(void*){}void* plr_encoder_submission(void*,void*,int64_t,uint32_t){return nullptr;}int plr_encoder_read(void*,uint8_t*,int,int*,int64_t*,uint32_t*,int*){return -1;}int plr_encoder_error(void*,char*,int){return -1;}
int plr_encoder_read_timed(void*,uint8_t*,int,int*,int64_t*,uint32_t*,int*,PlrEncoderTiming*){return -1;}
}
