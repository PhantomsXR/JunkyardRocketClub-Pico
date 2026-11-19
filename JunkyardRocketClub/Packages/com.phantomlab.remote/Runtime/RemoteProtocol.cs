using System;
using System.IO;
using UnityEngine;

namespace PhantomLab.Remote
{
    [Serializable]
    public sealed class RemoteSettings
    {
        public int eyeWidth = 1440, eyeHeight = 1440, framesPerSecond = 60;
        public int bitrateMbps = 30, signalingPort = 47771;
        public int h264Level = 51;
        public float trackingTimeout = .25f;
        public bool gameAudio = true;
        public void Validate()
        {
            if (eyeWidth < 256 || eyeWidth > 2560 || (eyeWidth & 1) != 0 ||
                eyeHeight < 256 || eyeHeight > 2560 || (eyeHeight & 1) != 0 ||
                framesPerSecond < 30 || framesPerSecond > 120 || bitrateMbps < 2 || bitrateMbps > 150 ||
                signalingPort < 0 || signalingPort > 65535 || !float.IsFinite(trackingTimeout) ||
                trackingTimeout < .05f || trackingTimeout > 2)
                throw new ArgumentOutOfRangeException(nameof(RemoteSettings));
            if(Array.IndexOf(new[]{31,32,40,41,42,50,51,52},h264Level)<0)throw new ArgumentOutOfRangeException(nameof(h264Level));
        }
    }

    [Serializable]
    public sealed class RemoteCapabilities
    {
        public int protocol = RemoteWire.Version;
        public string device;
        public int eyeWidth, eyeHeight;
        public float refreshRate;
        public bool opticalSeeThrough;
        public int h264Level=31,decoderWidth=1920,decoderHeight=1088;
        public Matrix4x4 leftProjection, rightProjection;
        public Pose leftEye, rightEye;
        public void Validate()
        {
            if (protocol != RemoteWire.Version || string.IsNullOrEmpty(device) || device.Length > 128 ||
                eyeWidth < 256 || eyeWidth > 8192 || eyeHeight < 256 || eyeHeight > 8192 ||
                !float.IsFinite(refreshRate) || refreshRate < 30 || refreshRate > 240 ||
                !RemoteWire.ValidProjection(leftProjection) || !RemoteWire.ValidProjection(rightProjection) ||
                !RemoteWire.ValidPose(leftEye, 1) || !RemoteWire.ValidPose(rightEye, 1))
                throw new InvalidDataException("Invalid remote XR capabilities.");
            if(Array.IndexOf(new[]{31,32,40,41,42,50,51,52},h264Level)<0||decoderWidth<512||decoderWidth>8192||decoderHeight<512||decoderHeight>8192)
                throw new InvalidDataException("Invalid H.264 decoder limits.");
        }
    }

    [Serializable]
    public sealed class RemoteStreamDescription
    {
        public int eyeWidth,eyeHeight,framesPerSecond,h264Level;
        public float HeaderFraction=>(float)RemoteWire.HeaderHeight/(eyeHeight+RemoteWire.HeaderHeight);
        public static RemoteSettings Select(RemoteSettings requested,RemoteCapabilities device)
        {
            var selected=new RemoteSettings{eyeWidth=requested.eyeWidth,eyeHeight=requested.eyeHeight,framesPerSecond=requested.framesPerSecond,
                h264Level=Math.Min(requested.h264Level,device.h264Level),bitrateMbps=requested.bitrateMbps,gameAudio=requested.gameAudio,
                signalingPort=requested.signalingPort,trackingTimeout=requested.trackingTimeout};
            (int frame,int second) Limits(int level)=>level switch{31=>(3600,108000),32=>(5120,216000),40 or 41=>(8192,245760),42=>(8704,522240),50=>(22080,589824),51=>(36864,983040),_=>(36864,2073600)};
            var limits=Limits(selected.h264Level);
            while(true)
            {
                int blocks=((selected.eyeWidth*2+15)/16)*((selected.eyeHeight+RemoteWire.HeaderHeight+15)/16);
                if(selected.eyeWidth*2<=device.decoderWidth&&selected.eyeHeight+RemoteWire.HeaderHeight<=device.decoderHeight&&blocks<=limits.frame&&blocks*selected.framesPerSecond<=limits.second)break;
                selected.eyeWidth=(selected.eyeWidth*9/10)/16*16;selected.eyeHeight=(selected.eyeHeight*9/10)/16*16;
                if(selected.eyeWidth<256||selected.eyeHeight<256)throw new NotSupportedException("This decoder cannot sustain the requested frame rate at the minimum supported stereo resolution.");
            }
            selected.Validate();return selected;
        }
        public static RemoteStreamDescription From(RemoteSettings settings)=>new RemoteStreamDescription{eyeWidth=settings.eyeWidth,eyeHeight=settings.eyeHeight,framesPerSecond=settings.framesPerSecond,h264Level=settings.h264Level};
        public void Validate(RemoteCapabilities device)
        {
            var settings=new RemoteSettings{eyeWidth=eyeWidth,eyeHeight=eyeHeight,framesPerSecond=framesPerSecond,h264Level=h264Level};settings.Validate();
            var selected=Select(settings,device);
            if(selected.eyeWidth!=eyeWidth||selected.eyeHeight!=eyeHeight||h264Level>device.h264Level)throw new InvalidDataException("Host stream exceeds advertised decoder limits.");
        }
    }

    public sealed class RemoteHand
    {
        public bool tracked, controller;
        public Pose grip = Pose.identity, aim = Pose.identity;
        public float trigger, squeeze;
        public Vector2 stick;
        public uint buttons, jointMask, jointTrackingMask;
        public readonly Pose[] joints = new Pose[26];
        public readonly float[] radii = new float[26];
    }

    public sealed class RemoteTracking
    {
        public uint sequence, origin;
        public double clientTime;
        public bool headTracked;
        public Pose head = Pose.identity;
        public readonly RemoteHand left = new RemoteHand(), right = new RemoteHand();
    }

    public struct RemoteFrame
    {
        public uint id, trackingSequence, origin;
        public Matrix4x4 leftRotationProjection, rightRotationProjection;
    }

    // Versioned, fixed-size bounds. Full snapshots also carry releases, so a lost
    // edge or a disconnected client cannot leave a trigger held indefinitely.
    public static class RemoteWire
    {
        public const int Version = 1, MaxPacket = 4096, HeaderHeight = 16, MetadataSlots = 128;
        public const byte Tracking = 1, Frame = 2, Haptic = 3, Ping = 4, Pong = 5;
        public static bool Newer(uint value, uint previous) => unchecked((int)(value - previous)) > 0;
        public static bool ValidPose(Pose p, float range = 1000)
        {
            var q = p.rotation;
            float norm = q.x*q.x + q.y*q.y + q.z*q.z + q.w*q.w;
            return float.IsFinite(p.position.sqrMagnitude) && p.position.sqrMagnitude <= range*range &&
                float.IsFinite(norm) && norm > .9f && norm < 1.1f;
        }
        public static bool ValidProjection(Matrix4x4 p)
        {
            for (int i = 0; i < 16; i++) if (!float.IsFinite(p[i])) return false;
            return p.m00 > .01f && p.m11 > .01f && Mathf.Abs(p.m32 + 1) < .01f &&
                Mathf.Abs(p.m33) < .001f && Mathf.Abs(p.determinant) > .000001f;
        }
        static void PoseWrite(BinaryWriter w, Pose p)
        { w.Write(p.position.x); w.Write(p.position.y); w.Write(p.position.z); w.Write(p.rotation.x); w.Write(p.rotation.y); w.Write(p.rotation.z); w.Write(p.rotation.w); }
        static Pose PoseRead(BinaryReader r)
        {
            var p = new Pose(new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()),
                new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()));
            if (!ValidPose(p)) throw new InvalidDataException("Invalid tracking pose.");
            p.rotation = p.rotation.normalized;
            return p;
        }
        static float Unit(BinaryReader r)
        { float v = r.ReadSingle(); if (!float.IsFinite(v) || v < 0 || v > 1) throw new InvalidDataException("Invalid input value."); return v; }
        static void HandWrite(BinaryWriter w, RemoteHand h)
        {
            w.Write(h.tracked); w.Write(h.controller); PoseWrite(w,h.grip); PoseWrite(w,h.aim);
            w.Write(h.trigger); w.Write(h.squeeze); w.Write(h.stick.x); w.Write(h.stick.y); w.Write(h.buttons); w.Write(h.jointMask);w.Write(h.jointTrackingMask);
            for (int i = 0; i < 26; i++) if ((h.jointMask & (1u << i)) != 0) { PoseWrite(w,h.joints[i]); w.Write(h.radii[i]); }
        }
        static void HandRead(BinaryReader r, RemoteHand h)
        {
            h.tracked = r.ReadBoolean(); h.controller = r.ReadBoolean(); h.grip = PoseRead(r); h.aim = PoseRead(r);
            h.trigger = Unit(r); h.squeeze = Unit(r); h.stick = new Vector2(r.ReadSingle(),r.ReadSingle());
            if (!float.IsFinite(h.stick.sqrMagnitude) || Mathf.Abs(h.stick.x)>1.01f || Mathf.Abs(h.stick.y)>1.01f) throw new InvalidDataException("Invalid stick.");
            h.buttons = r.ReadUInt32(); h.jointMask = r.ReadUInt32();h.jointTrackingMask=r.ReadUInt32();
            if((h.jointTrackingMask&~h.jointMask)!=0)throw new InvalidDataException("Invalid joint tracking flags.");
            if ((h.jointMask & 0xfc000000u) != 0 || !h.tracked && (h.buttons != 0 || h.trigger != 0 || h.squeeze != 0 || h.jointMask != 0))
                throw new InvalidDataException("Invalid hand state.");
            for (int i = 0; i < 26; i++) if ((h.jointMask & (1u << i)) != 0)
            { h.joints[i] = PoseRead(r); h.radii[i] = r.ReadSingle(); if (!float.IsFinite(h.radii[i]) || h.radii[i] < 0 || h.radii[i] > .1f) throw new InvalidDataException("Invalid joint radius."); }
        }
        public static byte[] Encode(RemoteTracking t)
        {
            using var s = new MemoryStream(2048); using var w = new BinaryWriter(s);
            w.Write(Tracking); w.Write(Version); w.Write(t.sequence); w.Write(t.origin); w.Write(t.clientTime); w.Write(t.headTracked);
            PoseWrite(w,t.head); HandWrite(w,t.left); HandWrite(w,t.right); return s.ToArray();
        }
        public static RemoteTracking DecodeTracking(byte[] bytes)
        {
            if (bytes == null || bytes.Length > MaxPacket) throw new InvalidDataException("Tracking packet too large.");
            using var s = new MemoryStream(bytes,false); using var r = new BinaryReader(s);
            if (r.ReadByte() != Tracking || r.ReadInt32() != Version) throw new InvalidDataException("Tracking protocol mismatch.");
            var t = new RemoteTracking { sequence=r.ReadUInt32(), origin=r.ReadUInt32(), clientTime=r.ReadDouble(), headTracked=r.ReadBoolean(), head=PoseRead(r) };
            if (!double.IsFinite(t.clientTime) || t.clientTime < 0) throw new InvalidDataException("Invalid tracking time.");
            HandRead(r,t.left); HandRead(r,t.right);
            if (s.Position != s.Length) throw new InvalidDataException("Trailing tracking data.");
            return t;
        }
        public static byte[] Encode(RemoteFrame frame)
        {
            using var s=new MemoryStream(144); using var w=new BinaryWriter(s);
            w.Write(Frame); w.Write(frame.id); w.Write(frame.trackingSequence); w.Write(frame.origin);
            for(int i=0;i<16;i++) w.Write(frame.leftRotationProjection[i]);
            for(int i=0;i<16;i++) w.Write(frame.rightRotationProjection[i]);
            return s.ToArray();
        }
        public static RemoteFrame DecodeFrame(byte[] bytes)
        {
            if(bytes==null || bytes.Length!=141) throw new InvalidDataException("Invalid frame metadata length.");
            using var s=new MemoryStream(bytes,false); using var r=new BinaryReader(s);
            if(r.ReadByte()!=Frame) throw new InvalidDataException("Invalid frame metadata.");
            var f=new RemoteFrame{id=r.ReadUInt32(),trackingSequence=r.ReadUInt32(),origin=r.ReadUInt32()};
            for(int i=0;i<16;i++){float v=r.ReadSingle();if(!float.IsFinite(v))throw new InvalidDataException(); f.leftRotationProjection[i]=v;}
            for(int i=0;i<16;i++){float v=r.ReadSingle();if(!float.IsFinite(v))throw new InvalidDataException(); f.rightRotationProjection[i]=v;}
            return f;
        }
        public static ushort MarkerChecksum(ushort id)
        {
            uint crc=0xffff;
            for(int i=0;i<16;i++){uint top=((crc>>15)^(uint)(id>>(15-i)))&1;crc=(crc<<1)&0xffff;if(top!=0)crc^=0x1021;}
            return (ushort)crc;
        }
    }
}
