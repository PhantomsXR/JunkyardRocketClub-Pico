#import <Foundation/Foundation.h>
#import <AVFoundation/AVFoundation.h>
#include <vector>
#include <cmath>
#include <cstdio>
#include <cstring>
extern "C" void* JRC_HighlightBegin(const char*,int,int);
extern "C" bool JRC_HighlightCanAccept(void*);
extern "C" int JRC_HighlightTryFrame(void*,const uint8_t*,const float*,int);
extern "C" int JRC_HighlightStatus(void*);
extern "C" const char* JRC_HighlightError(void*);
extern "C" void JRC_HighlightComplete(void*);
extern "C" void JRC_HighlightRelease(void*);
static void Step(){[[NSRunLoop currentRunLoop] runUntilDate:[NSDate dateWithTimeIntervalSinceNow:.002]];}
int main(int argc,const char** argv){@autoreleasepool{
    if(argc<2)return 2;int w=argc>2?atoi(argv[2]):320,h=argc>3?atoi(argv[3]):180,frames=argc>4?atoi(argv[4]):120;
    void* writer=JRC_HighlightBegin(argv[1],w,h);if(!writer){fprintf(stderr,"begin: %s\n",JRC_HighlightError(nullptr));return 3;}
    std::vector<uint8_t> rgba((size_t)w*h*4);std::vector<float> pcm(1600);int retries=0;CFAbsoluteTime started=CFAbsoluteTimeGetCurrent();
    for(int frame=0;frame<frames;frame++){
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){size_t i=((size_t)y*w+x)*4;rgba[i]=(x+frame*3)%256;rgba[i+1]=(y+frame*2)%256;rgba[i+2]=((x/24+y/24+frame/8)&1)?210:45;rgba[i+3]=255;}
        for(int n=0;n<1600;n++)pcm[n]=.12f*sinf(2*M_PI*440*(frame*1600+n)/48000.0);
        while(!JRC_HighlightCanAccept(writer)){if(JRC_HighlightStatus(writer)<0||CFAbsoluteTimeGetCurrent()-started>100){fprintf(stderr,"frame %d: %s\n",frame,JRC_HighlightError(writer));JRC_HighlightRelease(writer);return 4;}retries++;Step();}
        if(JRC_HighlightTryFrame(writer,rgba.data(),pcm.data(),(int)pcm.size())!=1){fprintf(stderr,"append: %s\n",JRC_HighlightError(writer));JRC_HighlightRelease(writer);return 5;}Step();
        if(argc>5&&!strcmp(argv[5],"cancel")&&frame==10){JRC_HighlightRelease(writer);CFAbsoluteTime until=CFAbsoluteTimeGetCurrent()+.5;while(CFAbsoluteTimeGetCurrent()<until)Step();NSString* path=[NSString stringWithUTF8String:argv[1]];for(NSString* file in @[path,[path stringByAppendingString:@".video.mp4"],[path stringByAppendingString:@".audio.m4a"]])if([[NSFileManager defaultManager] fileExistsAtPath:file])return 7;printf("native cancellation passed\n");return 0;}
    }
    JRC_HighlightComplete(writer);
    while(JRC_HighlightStatus(writer)!=2){if(JRC_HighlightStatus(writer)<0||CFAbsoluteTimeGetCurrent()-started>120){fprintf(stderr,"finish: %s\n",JRC_HighlightError(writer));JRC_HighlightRelease(writer);return 6;}Step();}
    printf("native encoder passed %dx%d frames=%d queueWaits=%d seconds=%.2f\n",w,h,frames,retries,CFAbsoluteTimeGetCurrent()-started);JRC_HighlightRelease(writer);return 0;
}}
