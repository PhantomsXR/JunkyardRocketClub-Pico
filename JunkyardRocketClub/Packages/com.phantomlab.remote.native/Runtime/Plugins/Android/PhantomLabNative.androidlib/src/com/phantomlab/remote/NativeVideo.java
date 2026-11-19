package com.phantomlab.remote;
public final class NativeVideo {
    static { System.loadLibrary("PhantomLabRemoteNative"); }
    private NativeVideo() {}
    public static void initialize() {}
}
