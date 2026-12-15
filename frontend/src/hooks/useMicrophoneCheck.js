import { useCallback, useEffect, useRef, useState } from "react";

import { createLevelMeter } from "../proctoring/audioLevel.js";
import { BASELINE_MS, noiseBaseline } from "../proctoring/voiceRules.js";

// The microphone part of the pre-exam check: a live level meter, then three seconds of silence
// to measure the room's own noise. The exam's voice check compares what it hears with that level.

const METER_MS = 100;

const MEASURING = { phase: "measuring", baseline: null };

/**
 * Measures `stream`'s microphone while it is set. Returns { level, phase, baseline, remainingMs,
 * measureAgain }: level is 0-255 for the meter, phase "measuring", "done" or "failed".
 */
export function useMicrophoneCheck(stream) {
  const [level, setLevel] = useState(0);
  const [result, setResult] = useState(MEASURING);
  const [remainingMs, setRemainingMs] = useState(BASELINE_MS);
  const samplesRef = useRef([]);
  const measureFromRef = useRef(0);

  const measureAgain = useCallback(() => {
    samplesRef.current = [];
    measureFromRef.current = performance.now();
    setResult(MEASURING);
  }, []);

  useEffect(() => {
    if (!stream) {
      return undefined;
    }
    let meter = null;
    let timer = null;
    let active = true;

    function sample() {
      const current = meter.read();
      const elapsed = performance.now() - measureFromRef.current;
      setLevel(current);
      if (elapsed < BASELINE_MS) {
        samplesRef.current = [...samplesRef.current, current];
        setRemainingMs(BASELINE_MS - elapsed);
        return;
      }
      setResult((previous) =>
        previous.phase === "measuring"
          ? { phase: "done", baseline: noiseBaseline(samplesRef.current) }
          : previous,
      );
    }

    createLevelMeter(stream).then(
      (created) => {
        if (!active) {
          created.close();
          return;
        }
        meter = created;
        samplesRef.current = [];
        measureFromRef.current = performance.now();
        setResult(MEASURING);
        timer = setInterval(sample, METER_MS);
      },
      () => active && setResult({ phase: "failed", baseline: null }),
    );
    return () => {
      active = false;
      clearInterval(timer);
      meter?.close();
    };
  }, [stream]);

  return { level, ...result, remainingMs, measureAgain };
}
