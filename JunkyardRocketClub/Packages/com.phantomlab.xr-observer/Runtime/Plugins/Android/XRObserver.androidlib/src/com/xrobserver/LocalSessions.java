package com.xrobserver;
import android.content.Context;
import android.net.nsd.NsdManager;
import android.net.nsd.NsdServiceInfo;
import android.net.wifi.WifiManager;
import org.json.JSONObject;
import java.net.Inet4Address;
import java.net.InetAddress;
import android.os.Build;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.ConcurrentLinkedQueue;
public final class LocalSessions {
 private final String TYPE;
 private final NsdManager manager; private final WifiManager wifi;
 private final ConcurrentLinkedQueue<String> events=new ConcurrentLinkedQueue<>();
 private final Set<String> live=new HashSet<>();private final ArrayDeque<NsdServiceInfo> pending=new ArrayDeque<>();
 private NsdManager.DiscoveryListener browser;private NsdManager.RegistrationListener publisher;private WifiManager.MulticastLock lock;
 private boolean closed,resolving;
 public LocalSessions(Context context){this(context,"_uxrobs._tcp.");}
 public LocalSessions(Context context,String type){if(!"_uxrobs._tcp.".equals(type))throw new IllegalArgumentException("Unsupported room service");TYPE=type;manager=(NsdManager)context.getSystemService(Context.NSD_SERVICE);wifi=(WifiManager)context.getApplicationContext().getSystemService(Context.WIFI_SERVICE);}
 private void emit(JSONObject value){if(!closed&&events.size()<128)events.add(value.toString());}
 private void event(String kind,String key){try{emit(new JSONObject().put("kind",kind).put("key",key));}catch(Exception ignored){}}
 private void error(String text){try{emit(new JSONObject().put("kind","error").put("error",text));}catch(Exception ignored){}}
 public String poll(){return events.poll();}
 public synchronized void browse(){
  if(closed||browser!=null)return;
  if(wifi!=null){lock=wifi.createMulticastLock("XR Observer discovery");lock.setReferenceCounted(false);lock.acquire();}
  browser=new NsdManager.DiscoveryListener(){
   public void onDiscoveryStarted(String t){}
   public void onDiscoveryStopped(String t){}
   public void onStartDiscoveryFailed(String t,int code){error("自动发现未能启动，请检查本地网络权限（"+code+"）");}
   public void onStopDiscoveryFailed(String t,int code){}
   public void onServiceFound(NsdServiceInfo info){synchronized(LocalSessions.this){if(closed||live.size()>=48||!TYPE.equals(info.getServiceType())||!live.add(info.getServiceName()))return;pending.add(info);resolveNext();}}
   public void onServiceLost(NsdServiceInfo info){synchronized(LocalSessions.this){live.remove(info.getServiceName());event("remove",info.getServiceName());}}
  };
  manager.discoverServices(TYPE,NsdManager.PROTOCOL_DNS_SD,browser);
 }
 private synchronized void resolveNext(){
  if(closed||resolving||pending.isEmpty())return;NsdServiceInfo info=pending.remove();resolving=true;
  try{manager.resolveService(info,new NsdManager.ResolveListener(){
   public void onResolveFailed(NsdServiceInfo ignored,int code){synchronized(LocalSessions.this){resolving=false;live.remove(info.getServiceName());resolveNext();}}
   public void onServiceResolved(NsdServiceInfo resolved){synchronized(LocalSessions.this){
    try{InetAddress address=resolved.getHost();if(Build.VERSION.SDK_INT>=34)for(InetAddress candidate:resolved.getHostAddresses())if(candidate instanceof Inet4Address){address=candidate;break;}
    if(!closed&&live.contains(info.getServiceName())&&address instanceof Inet4Address){
     JSONObject e=new JSONObject().put("kind","found").put("key",info.getServiceName()).put("address",address.getHostAddress()).put("port",resolved.getPort());
     Map<String,byte[]> attrs=resolved.getAttributes();for(String k:new String[]{"v","room","name","pin","sig"}){byte[] bytes=attrs.get(k);if(bytes!=null&&bytes.length<=255)e.put(k,new String(bytes,StandardCharsets.UTF_8));}emit(e);
    }}catch(Exception ignored){}resolving=false;resolveNext();
   }}
  });}catch(RuntimeException failure){resolving=false;pending.clear();live.remove(info.getServiceName());error("房间解析失败，请检查网络与本地网络权限");}
 }
 public synchronized void publish(String serviceName,int port,String room,String name,String pin,String signature){
  if(closed)return;stopPublish();NsdServiceInfo info=new NsdServiceInfo();info.setServiceName(serviceName);info.setServiceType(TYPE);info.setPort(port);
  info.setAttribute("v","1");info.setAttribute("room",room);info.setAttribute("name",name);info.setAttribute("pin",pin);info.setAttribute("sig",signature);
  publisher=new NsdManager.RegistrationListener(){
   public void onServiceRegistered(NsdServiceInfo service){event("ready","");}
   public void onServiceUnregistered(NsdServiceInfo service){}
   public void onRegistrationFailed(NsdServiceInfo service,int code){error("房间发布失败，可使用邀请地址（"+code+"）");}
   public void onUnregistrationFailed(NsdServiceInfo service,int code){}
  };manager.registerService(info,NsdManager.PROTOCOL_DNS_SD,publisher);
 }
 public synchronized void stopPublish(){if(publisher!=null){try{manager.unregisterService(publisher);}catch(RuntimeException ignored){}publisher=null;}}
 public synchronized void close(){if(closed)return;closed=true;stopPublish();if(browser!=null){try{manager.stopServiceDiscovery(browser);}catch(RuntimeException ignored){}browser=null;}pending.clear();live.clear();events.clear();if(lock!=null&&lock.isHeld())lock.release();lock=null;}
}
