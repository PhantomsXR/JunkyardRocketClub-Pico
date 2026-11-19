#include "api.h"
#include "srtp.h"
#include <mutex>
#include <cstring>
struct Crypto {srtp_t session=nullptr;bool sending;std::mutex mutex;};
extern "C" {
int plr_abi(){return 1;}
int plr_features(){
#ifdef __APPLE__
return 15;
#else
return 19;
#endif
}
void* plr_srtp_create(const uint8_t* key,int size,uint32_t ssrc,int sending){
 if(!key||size!=30||!ssrc)return nullptr;
 static std::once_flag once;static srtp_err_status_t initialized;
 std::call_once(once,[]{initialized=srtp_init();});if(initialized!=srtp_err_status_ok)return nullptr;
 auto* c=new Crypto();c->sending=sending!=0;srtp_policy_t p{};
 srtp_crypto_policy_set_aes_cm_128_hmac_sha1_80(&p.rtp);srtp_crypto_policy_set_aes_cm_128_hmac_sha1_80(&p.rtcp);
 p.ssrc.type=ssrc_specific;p.ssrc.value=ssrc;p.key=const_cast<uint8_t*>(key);p.window_size=1024;p.allow_repeat_tx=0;
 if(srtp_create(&c->session,&p)!=srtp_err_status_ok){delete c;return nullptr;}return c;
}
int plr_srtp_transform(void* context,uint8_t* bytes,int* length,int capacity,int rtcp){
 if(!context||!bytes||!length||*length<12||*length>capacity)return -1;
 auto* c=static_cast<Crypto*>(context);if(c->sending&&capacity-*length<SRTP_MAX_TRAILER_LEN+4)return -2;
 std::lock_guard<std::mutex> lock(c->mutex);
 return c->sending?(rtcp?srtp_protect_rtcp(c->session,bytes,length):srtp_protect(c->session,bytes,length)):
 (rtcp?srtp_unprotect_rtcp(c->session,bytes,length):srtp_unprotect(c->session,bytes,length));
}
void plr_srtp_destroy(void* context){if(!context)return;auto* c=static_cast<Crypto*>(context);srtp_dealloc(c->session);delete c;}
}
