#pragma once
#include <stdint.h>
#ifdef _WIN32
#define PLR __declspec(dllexport)
#else
#define PLR __attribute__((visibility("default")))
#endif
#ifdef __cplusplus
extern "C" {
#endif
PLR int plr_abi();
PLR int plr_features();
PLR void* plr_srtp_create(const uint8_t* key,int keyBytes,uint32_t ssrc,int sending);
PLR int plr_srtp_transform(void* context,uint8_t* bytes,int* length,int capacity,int rtcp);
PLR void plr_srtp_destroy(void* context);
PLR void* plr_encoder_create(int width,int height,int fps,int bitrate);
PLR void plr_encoder_close(void* encoder);
PLR void plr_encoder_early_commit(void* encoder,int enabled);
PLR void plr_encoder_keyframe(void* encoder);
PLR void* plr_encoder_submission(void* encoder,void* texture,int64_t pts,uint32_t id);
typedef struct PlrEncoderTiming { double gpuPrepareMs,codecMs,outputWaitMs,renderQueueMs,gpuWaitMs,gpuCommandMs; } PlrEncoderTiming;
PLR int plr_encoder_read_timed(void* encoder,uint8_t* bytes,int capacity,int* length,int64_t* pts,uint32_t* id,int* keyframe,PlrEncoderTiming* timing);
PLR int plr_encoder_read(void* encoder,uint8_t* bytes,int capacity,int* length,int64_t* pts,uint32_t* id,int* keyframe);
PLR int plr_encoder_error(void* encoder,char* text,int capacity);
PLR void* plr_render_event();
PLR void* plr_decoder_create(int width,int height,const char* codec,const uint8_t* sps,int spsBytes,const uint8_t* pps,int ppsBytes,int lowLatency);
PLR int plr_decoder_push(void* decoder,const uint8_t* bytes,int length,int64_t pts,int keyframe);
PLR int plr_decoder_status(void* decoder,uint64_t* texture,int64_t* pts,int* frames,char* error,int capacity);
PLR int plr_decoder_push_view(void* decoder,const uint8_t* bytes,int length,int64_t pts,int keyframe,const float* rotation,uint32_t origin);
PLR void* plr_decoder_submission(void* decoder,int frame);
PLR uint64_t plr_decoder_pose_texture(void* decoder);
typedef struct PlrDecoderStats { uint64_t accepted,submitted,decoded,discardedOutputs,queueResets,latched;double queueMs,decodeMs,renderWaitMs; } PlrDecoderStats;
PLR int plr_decoder_stats(void* decoder,PlrDecoderStats* stats);
PLR void plr_decoder_close(void* decoder);
#ifdef __cplusplus
}
#endif
