<p align="center">
  <img src="docs/images/icon.png" width="56" height="56" alt="">
</p>
<h1 align="center">Capture it!</h1>
<p align="center">
  An experimental Windows recorder for NVIDIA GPUs.<br>
  Direct display buffer access through NVAPI · Hardware encoding with NVENC
</p>
<p align="center">
  <strong>Capture it! bypasses most screen capture protections.</strong><br>
  It can capture OTT videos and online lectures, as well as ESP overlays and menus from cheats with capture protection.
</p>

<br>

<p align="center" style="color: #6e7681; font-size: 12px; line-height: 1.6;">
  <sub>
    <strong>Warning:</strong> This app is simply a screen recording tool, not a hacking tool designed to bypass DRM.<br>
    Please respect copyright laws and remember that you are solely responsible for how you use this app.
  </sub>
</p>
<p align="center">
  <strong><a href="https://github.com/Volalume/Capture-it/releases/latest/download/CaptureIt-win-x64.zip">Download for Windows x64 (ZIP)</a></strong>
  &nbsp; · &nbsp; <a href="https://github.com/Volalume/Capture-it/releases/latest">Release notes</a>
  &nbsp; · &nbsp; <a href="BUILDING.md">Build from source</a>
</p>

![Capture it! recording screen with the monitor selector, preview off, recording controls and frame counters](docs/images/capture.png)

> [!IMPORTANT]
> **Check preview first.** The display buffer read uses an undocumented NVAPI interface. On our RTX 4070 SUPER with driver 621.47, NVAPI initialized successfully but the driver denied the first frame read (`-137`). If that happens, preview and recording are unavailable. Capture it! shows the error and stops.

## First recording

The ZIP includes the .NET 10 desktop runtime, native bridge, FFmpeg, FFprobe and fonts. You need 64-bit Windows, an NVIDIA display driver and a GPU that supports your chosen NVENC codec. **English is the default.** To switch to Korean, open the language menu above **Recordings** in the lower left.

1. Extract **CaptureIt-win-x64.zip** and run **CaptureIt.exe** inside the `CaptureIt` folder. Keep the extracted files together.
2. In **Capture**, select the monitor connected to your NVIDIA GPU. Click **Start preview** in the upper right.
3. If you see your desktop, press **Ctrl + Alt + F7** to start recording. Press it again to stop. Open **Recordings** in the lower left to find the file.

The defaults are **H.264 · MKV · original resolution · 60 FPS target**. Audio starts off. To change settings, stop recording, turn off preview and click **Save settings** after making your changes.

## Menu guide

<table>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/images/video.png"><img src="docs/images/video.png" alt="Video settings with H.264, CQP, preset P4 and advanced controls"></a>
      <h3>Video</h3>
      Choose H.264, HEVC or AV1. Use CQP for a fixed quantizer or CBR and VBR for a bitrate target. Tune presets P1–P7, keyframe spacing, look-ahead and spatial AQ.
    </td>
    <td width="50%" valign="top">
      <a href="docs/images/output.png"><img src="docs/images/output.png" alt="Output settings with resolution, target FPS, MKV and example save folders"></a>
      <h3>Output</h3>
      Keep the original size or scale up to 4K. Pick MKV or MP4, set the target FPS and choose separate folders for recordings and PNG screenshots. Preview the filename as you type.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <a href="docs/images/audio.png"><img src="docs/images/audio.png" alt="Audio settings with desktop and microphone enabled at 192 kbps"></a>
      <h3>Audio</h3>
      Capture desktop sound and microphone input through WASAPI. Mix them into one AAC track or keep them separate so you can adjust your voice in the edit.
    </td>
    <td width="50%" valign="top">
      <a href="docs/images/hotkeys.png"><img src="docs/images/hotkeys.png" alt="Hotkey assignments for recording, pause and screenshots"></a>
      <h3>Hotkeys</h3>
      Select a shortcut and press the new key combination. Press Esc to cancel or use the × beside a binding to clear it.
    </td>
  </tr>
</table>

| Action | Default shortcut |
| --- | --- |
| Start or stop recording | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F7</kbd> |
| Pause or resume | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F8</kbd> |
| Save the current frame as a PNG during preview or recording | <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>F9</kbd> |

<details>
<summary><strong>Reading the frame counters</strong></summary>

The status bar shows capture FPS, encoding FPS and dropped frames. Open **Statistics** to compare the target FPS with the rate of unique frames. A static desktop can produce many identical reads. Statistics also shows frame read time, preview upload call time and the size of the CPU buffer.

![Statistics panel with separate fields for unique frames, timing, CPU memory and target FPS](docs/images/statistics.png)

</details>

<details>
<summary><strong>What does NVAPI error -137 mean?</strong></summary>

**NVAPI_INVALID_USER_PRIVILEGE** means the driver denied access to the display buffer. Changing the bitrate or codec cannot grant that access. Capture it! uses NVAPI exclusively for screen capture and has no alternate capture backend.

![Expanded error dialog showing the NVAPI access denial code](docs/images/nvapi-error.png)

</details>

---

Record only content you own or have permission to capture. You are responsible for your use of this software. This project does not encourage DRM circumvention or unlawful recording.

[MIT license](LICENSE) · [Third-party software and fonts](THIRD-PARTY.md)
