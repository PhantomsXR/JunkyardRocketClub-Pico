package com.jrc.friends;

import android.content.Context;
import android.media.AudioFormat;
import android.media.AudioManager;
import android.media.AudioRecord;
import android.media.MediaRecorder;
import android.media.audiofx.AcousticEchoCanceler;
import android.media.audiofx.NoiseSuppressor;

/** Voice-communication input with platform AEC. No file recording or local playback. */
public final class RoomMicrophone {
    private AudioRecord recorder;
    private AcousticEchoCanceler echo;
    private NoiseSuppressor noise;
    private AudioManager manager;
    private int previousMode;
    private final short[] frame = new short[320];
    private int filled;
    public RoomMicrophone(Context context) {
        try {
            manager = (AudioManager)context.getSystemService(Context.AUDIO_SERVICE);
            previousMode = manager.getMode();
            manager.setMode(AudioManager.MODE_IN_COMMUNICATION);
            int minimum = AudioRecord.getMinBufferSize(16000, AudioFormat.CHANNEL_IN_MONO, AudioFormat.ENCODING_PCM_16BIT);
            if (minimum <= 0) throw new IllegalStateException("16kHz voice input unsupported");
            recorder = new AudioRecord(MediaRecorder.AudioSource.VOICE_COMMUNICATION, 16000,
                AudioFormat.CHANNEL_IN_MONO, AudioFormat.ENCODING_PCM_16BIT, Math.max(minimum * 2, 6400));
            if (recorder.getState() != AudioRecord.STATE_INITIALIZED) throw new IllegalStateException("Microphone initialization failed");
            int session = recorder.getAudioSessionId();
            if (AcousticEchoCanceler.isAvailable()) { echo = AcousticEchoCanceler.create(session); if (echo != null) echo.setEnabled(true); }
            if (NoiseSuppressor.isAvailable()) { noise = NoiseSuppressor.create(session); if (noise != null) noise.setEnabled(true); }
            recorder.startRecording();
            if (recorder.getRecordingState() != AudioRecord.RECORDSTATE_RECORDING) throw new IllegalStateException("Microphone is busy");
        } catch (RuntimeException error) { close(); throw error; }
    }
    public short[] read() {
        if (recorder == null) return null;
        int n = recorder.read(frame, filled, frame.length - filled, AudioRecord.READ_NON_BLOCKING);
        if (n < 0) throw new IllegalStateException("Microphone read failed: " + n);
        filled += n;
        if (filled < frame.length) return null;
        filled = 0;
        return frame.clone();
    }
    public boolean hasEchoCancellation() { return echo != null && echo.getEnabled(); }
    public void close() {
        if (recorder != null) { try { recorder.stop(); } catch (IllegalStateException ignored) {} recorder.release(); recorder = null; }
        if (echo != null) { echo.release(); echo = null; }
        if (noise != null) { noise.release(); noise = null; }
        if (manager != null) { if (manager.getMode() == AudioManager.MODE_IN_COMMUNICATION) manager.setMode(previousMode); manager = null; }
        filled = 0;
    }
}
