// Hardware smoke/performance test, not a Unity player or headset validation.
#include "../src/encoder_metal.mm"
#include <iostream>
#include <thread>
#include <algorithm>
#include <map>
#include <fstream>
static std::atomic<int> decoded{0},bad{0};
static void decodedFrame(void*,void* context,OSStatus status,VTDecodeInfoFlags,CVImageBufferRef image,CMTime pts,CMTime){
 auto expected=std::unique_ptr<int64_t>(static_cast<int64_t*>(context));
 if(status||!image||CMTimeCompare(pts,CMTimeMake(*expected,1000000))){bad++;return;}
 CVPixelBufferLockBaseAddress(image,kCVPixelBufferLock_ReadOnly);auto b=static_cast<uint8_t*>(CVPixelBufferGetBaseAddress(image));size_t stride=CVPixelBufferGetBytesPerRow(image);int h=(int)CVPixelBufferGetHeight(image);
 // Input top red/bottom blue, production compute flips vertical before encoding.
 auto top=b+stride*(h/4)+4*320;auto bottom=b+stride*(h*3/4)+4*320;
 if(top[0]<180||top[2]>60||bottom[2]<180||bottom[0]>60)bad++;
 CVPixelBufferUnlockBaseAddress(image,kCVPixelBufferLock_ReadOnly);if(*expected>500000)decoded++;
}
static std::vector<std::vector<uint8_t>> nals(const std::vector<uint8_t>& b){std::vector<std::vector<uint8_t>> out;size_t start=0;for(size_t i=0;i+3<b.size();i++)if(b[i]==0&&b[i+1]==0&&b[i+2]==0&&b[i+3]==1){if(start)out.emplace_back(b.begin()+start,b.begin()+i);start=i+4;i+=3;}if(start<b.size())out.emplace_back(b.begin()+start,b.end());return out;}
int main(int argc,char** argv){@autoreleasepool{
 const int width=argc>1?std::stoi(argv[1]):1280,height=argc>2?std::stoi(argv[2]):800,bitrate=argc>3?std::stoi(argv[3]):15000000;
 std::ofstream dump;if(argc>4){dump.open(argv[4],std::ios::binary);dump.write("PLR1",4);for(uint32_t n:{(uint32_t)width,(uint32_t)height,60u,210u})dump.write((const char*)&n,4);}
 auto device=MTLCreateSystemDefaultDevice();if(!device){std::cerr<<"Metal device unavailable\n";return 1;}auto queue=[device newCommandQueue];
 auto descriptor=[MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatBGRA8Unorm width:width height:height mipmapped:NO];descriptor.storageMode=MTLStorageModeShared;descriptor.usage=MTLTextureUsageShaderRead;
 auto texture=[device newTextureWithDescriptor:descriptor];std::vector<uint8_t> pixels(width*height*4,0);for(int y=0;y<height;y++)for(int x=0;x<width;x++){int i=(y*width+x)*4;pixels[i+(y<height/2?2:0)]=255;pixels[i+3]=255;}[texture replaceRegion:MTLRegionMake2D(0,0,width,height) mipmapLevel:0 withBytes:pixels.data() bytesPerRow:width*4];
 auto encoder=std::make_shared<plr::Encoder>(width,height,60);if(!encoder->initialize(bitrate)){std::cerr<<encoder->error<<"\n";return 2;}
 if(!encoder->setupMetal(device)){std::cerr<<encoder->error;return 2;}
 VTDecompressionSessionRef decoder=nullptr;CMVideoFormatDescriptionRef format=nullptr;
 int encoded=0;uint32_t dumped=0;std::vector<double> latency;std::map<uint32_t,std::chrono::steady_clock::time_point> submitted;
 auto begin=std::chrono::steady_clock::now();auto now=[](){return std::chrono::steady_clock::now();};
 auto drain=[&](){std::deque<plr::Encoded> frames;{std::lock_guard<std::mutex> l(encoder->mutex);frames.swap(encoder->output);if(!encoder->error.empty()){std::cerr<<encoder->error<<"\n";bad++;}}
  for(auto& frame:frames){if(dump){uint32_t size=(uint32_t)frame.bytes.size();uint8_t key=frame.key;dump.write((const char*)&size,4);dump.write((const char*)&frame.pts,8);dump.write((const char*)&frame.id,4);dump.write((const char*)&key,1);dump.write((const char*)frame.bytes.data(),size);dumped++;}if(frame.id>30){encoded++;latency.push_back(std::chrono::duration<double,std::milli>(now()-submitted[frame.id]).count());}auto units=nals(frame.bytes);
   if(!decoder){std::vector<const uint8_t*> p;std::vector<size_t> s;for(auto& n:units)if((n[0]&31)==7||(n[0]&31)==8){p.push_back(n.data());s.push_back(n.size());}if(p.size()!=2||CMVideoFormatDescriptionCreateFromH264ParameterSets(nullptr,2,p.data(),s.data(),4,&format)){bad++;continue;}
    VTDecompressionOutputCallbackRecord callback{decodedFrame,nullptr};NSDictionary* spec=@{(id)kVTVideoDecoderSpecification_RequireHardwareAcceleratedVideoDecoder:@YES};NSDictionary* attributes=@{(id)kCVPixelBufferPixelFormatTypeKey:@(kCVPixelFormatType_32BGRA),(id)kCVPixelBufferIOSurfacePropertiesKey:@{}};
    if(VTDecompressionSessionCreate(nullptr,format,(__bridge CFDictionaryRef)spec,(__bridge CFDictionaryRef)attributes,&callback,&decoder)){bad++;continue;}
   }
   std::vector<uint8_t> avcc;for(auto& n:units){uint32_t size=(uint32_t)n.size();avcc.insert(avcc.end(),{(uint8_t)(size>>24),(uint8_t)(size>>16),(uint8_t)(size>>8),(uint8_t)size});avcc.insert(avcc.end(),n.begin(),n.end());}
   CMBlockBufferRef block;CMBlockBufferCreateWithMemoryBlock(nullptr,nullptr,avcc.size(),nullptr,nullptr,0,avcc.size(),0,&block);CMBlockBufferReplaceDataBytes(avcc.data(),block,0,avcc.size());CMSampleBufferRef sample;
   CMSampleTimingInfo timing{CMTimeMake(1,60),CMTimeMake(frame.pts,1000000),kCMTimeInvalid};size_t size=avcc.size();CMSampleBufferCreateReady(nullptr,block,format,1,1,&timing,1,&size,&sample);auto expected=new int64_t(frame.pts);
   if(VTDecompressionSessionDecodeFrame(decoder,sample,kVTDecodeFrame_EnableAsynchronousDecompression,expected,nullptr)){bad++;delete expected;}
   CFRelease(sample);CFRelease(block);
  }
 };
 for(uint32_t id=1;id<=210;id++){
  auto due=begin+std::chrono::microseconds(id*1000000/60);while(now()<due){drain();std::this_thread::sleep_for(std::chrono::milliseconds(1));}
  auto job=new plr::Job();job->owner=encoder;job->id=id;job->pts=id*1000000/60;submitted[id]=now();auto command=[queue commandBuffer];encoder->submit(texture,command,job);[command commit];drain();
 }
 auto deadline=now()+std::chrono::milliseconds(500);while(encoded<180&&now()<deadline){drain();std::this_thread::sleep_for(std::chrono::milliseconds(1));}
 if(dump){dump.seekp(16);dump.write((const char*)&dumped,4);dump.close();}
 if(decoder)VTDecompressionSessionWaitForAsynchronousFrames(decoder);double elapsed=std::chrono::duration<double>(now()-begin).count()-.5;std::sort(latency.begin(),latency.end());
 bool passed=encoded==180&&decoded==180&&bad==0;std::cout<<"{\"passed\":"<<(passed?"true":"false")<<",\"width\":"<<width<<",\"height\":"<<height<<",\"bitrate\":"<<bitrate<<",\"inputFrames\":180,\"warmupFrames\":30,\"hardwareEncoded\":"<<encoded<<",\"hardwareDecoded\":"<<decoded<<",\"badPtsOrColors\":"<<bad<<",\"fpsIncludingDrain\":"<<encoded/elapsed<<",\"encodeP95Ms\":"<<(latency.empty()?0:latency[(latency.size()-1)*95/100])<<",\"headsetValidated\":false}"<<std::endl;
 encoder->close();if(decoder){VTDecompressionSessionInvalidate(decoder);CFRelease(decoder);}if(format)CFRelease(format);std::this_thread::sleep_for(std::chrono::milliseconds(100));return passed?0:3;
}}
