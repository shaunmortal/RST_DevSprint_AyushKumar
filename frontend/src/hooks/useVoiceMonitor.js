import { useEffect, useRef, useState } from "react";

import { createLevelMeter } from "../proctoring/audioLevel.js";
import {
  applyVoiceSample,
  INITIAL_VOICE_STATE,
  isVoiceLevel,
  VOICE_SAMPLE_MS,
} from "../proctoring/voiceRules.js";
import { createActivityReporter } from "./useExamMonitor.js";

// The microphone check during a camera exam. The speech-band level is compared on this device
// with the room's noise measured before the exam; only the resulting events are sent. Like every
// other monitoring signal, they are for the examiner to review and never change marks.

export const VOICE_NOTICE =
  "Talking is not permitted during the examination. This has been recorded.";
const VOICE_DETAILS = "Speaking or another voice was heard.";
const NOTICE_MS = 8000;

/**
 * Listens to `stream`'s microphone while `enabled`. `baseline` is the room's noise level from the
 * pre-exam check. Returns { micOn, levelRef, notice, dismiss }: levelRef.current is the latest
 * level (0-255) for a level bar, notice is true for a while after a voice was recorded.
 */
export function useVoiceMonitor({ attemptId, enabled, stream, baseline }) {
  const [micOn, setMicOn] = useState(false);
  const [notice, setNotice] = useState(false);
  const levelRef = useRef(0);

  useEffect(() => {
    const track = stream?.getAudioTracks()[0];
    if (!enabled || !track) {
      return undefined;
    }
    const reporter = createActivityReporter(attemptId, "voice");
    let meter = null;
    let timer = null;
    let running = true;
    let rules = INITIAL_VOICE_STATE;

    function report(event) {
      reporter.report({ ...event, clientTime: new Date().toISOString() });
    }

    function micOff(details) {
      setMicOn(false);
      report({ eventType: "MicrophoneOff", details, warningShown: "Microphone off" });
    }

    function sample() {
      const level = meter.read();
      levelRef.current = level;
      const result = applyVoiceSample(rules, isVoiceLevel(level, baseline ?? 0), performance.now());
      rules = result.state;
      for (const event of result.events) {
        report({ ...event, details: VOICE_DETAILS, warningShown: VOICE_NOTICE });
        setNotice(true);
      }
    }

    const handleEnded = () => micOff("The microphone stopped during the exam.");
    const handleMute = () => micOff("The microphone was muted during the exam.");
    const handleUnmute = () => setMicOn(true);
    track.addEventListener("ended", handleEnded);
    track.addEventListener("mute", handleMute);
    track.addEventListener("unmute", handleUnmute);
    createLevelMeter(stream).then(
      (created) => {
        if (!running) {
          created.close();
          return;
        }
        meter = created;
        setMicOn(track.readyState === "live" && !track.muted);
        timer = setInterval(sample, VOICE_SAMPLE_MS);
      },
      () => running && micOff("The microphone level could not be read on this device."),
    );
    window.addEventListener("online", reporter.retry);

    return () => {
      running = false;
      clearInterval(timer);
      meter?.close();
      track.removeEventListener("ended", handleEnded);
      track.removeEventListener("mute", handleMute);
      track.removeEventListener("unmute", handleUnmute);
      window.removeEventListener("online", reporter.retry);
      reporter.stop();
    };
  }, [attemptId, enabled, stream, baseline]);

  useEffect(() => {
    if (!notice) {
      return undefined;
    }
    const timer = setTimeout(() => setNotice(false), NOTICE_MS);
    return () => clearTimeout(timer);
  }, [notice]);

  return {
    micOn: enabled && micOn,
    levelRef,
    notice: enabled && notice,
    dismiss: () => setNotice(false),
  };
}
