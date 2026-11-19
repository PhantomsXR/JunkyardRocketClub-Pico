# Changelog

## Unreleased

- Extract camera capture, bounded writer/audio timeline, Android/iOS codecs and gallery export into an optional project-independent package.
- Expose capture resolution/frequency settings, stable failure codes and capture diagnostics.
- Preserve timestamped Android encoding, signed JNI buffers, target retirement and export retries.
- Apply the gallery deadline/coalesced-retry contract to iOS as well as Android.
