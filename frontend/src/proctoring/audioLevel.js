// Reads the loudness of the speech band from a microphone track with a Web Audio AnalyserNode.
// The sound is analysed in this browser and is not sent anywhere.

import { speechBandLevel } from "./voiceRules.js";

const FFT_SIZE = 1024;

/**
 * Starts reading `stream`'s microphone. Resolves to { read(), close() }, where read() returns the
 * current speech-band level (0-255). Rejects when the browser has no Web Audio or no audio track.
 */
export async function createLevelMeter(stream) {
  const track = stream.getAudioTracks()[0];
  if (!track || typeof AudioContext === "undefined") {
    throw new Error("No microphone track to measure.");
  }
  const context = new AudioContext();
  // Created inside the student's click or after a permission prompt; resume in case it starts suspended.
  await context.resume().catch(() => {});
  const source = context.createMediaStreamSource(new MediaStream([track]));
  const analyser = context.createAnalyser();
  analyser.fftSize = FFT_SIZE;
  source.connect(analyser);
  const bins = new Uint8Array(analyser.frequencyBinCount);
  return {
    read() {
      analyser.getByteFrequencyData(bins);
      return speechBandLevel(bins, context.sampleRate);
    },
    close() {
      source.disconnect();
      context.close().catch(() => {});
    },
  };
}
