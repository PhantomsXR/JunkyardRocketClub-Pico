# Unity calls this bridge by name through AndroidJavaClass.
-keep class com.phantomlab.remote.NativeVideo {
    public static void initialize();
}
