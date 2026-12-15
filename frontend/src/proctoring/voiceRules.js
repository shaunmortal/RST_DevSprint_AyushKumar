// Pure rules for the in-browser microphone check: the loudness of the speech band, and when that
// sound counts as someone speaking. Nothing here touches Web Audio, so Node can test it.
//
// Every number below is a calibration knob: microphones, rooms and voices differ. A voice event
// is a review signal for the examiner, never proof of cheating: it can be the candidate reading
// aloud, or someone speaking in the next room.

/** How often the level is read during the exam. */
export const VOICE_SAMPLE_MS = 250;

/** How long the candidate is asked to stay silent so the room's own noise can be measured. */
export const BASELINE_MS = 3000;

/** The frequencies that carry most of the energy of speech. */
const SPEECH_LOW_HZ = 300;
const SPEECH_HIGH_HZ = 3400;

/** Level (0-255, as the analyser reports it) above the room's baseline that counts as a voice. */
const VOICE_MARGIN = 14;

/** An episode starts when voice-level sound adds up to START_VOICED_MS within WINDOW_MS... */
const WINDOW_MS = 4000;
const START_VOICED_MS = 2000;
/** ...and ends after this much quiet, so one conversation is recorded once. */
const QUIET_TO_END_MS = 5000;

/**
 * The average level of the analyser's frequency bins (getByteFrequencyData) between 300 and
 * 3400 Hz. `bins` covers 0 Hz to half the sample rate.
 */
export function speechBandLevel(bins, sampleRate) {
  const binHz = sampleRate / 2 / bins.length;
  const from = Math.max(0, Math.floor(SPEECH_LOW_HZ / binHz));
  const to = Math.min(bins.length - 1, Math.ceil(SPEECH_HIGH_HZ / binHz));
  if (to < from) {
    return 0;
  }
  let sum = 0;
  for (let index = from; index <= to; index += 1) {
    sum += bins[index];
  }
  return sum / (to - from + 1);
}

/** The room's noise level: the average of the levels measured while the candidate was silent. */
export function noiseBaseline(levels) {
  return levels.length === 0 ? 0 : levels.reduce((sum, level) => sum + level, 0) / levels.length;
}

export function isVoiceLevel(level, baseline) {
  return level >= baseline + VOICE_MARGIN;
}

// voicedAt: the times of the voice-level samples in the last WINDOW_MS; since: the first of them
// when the episode started; lastVoicedAt: the latest voice-level sample.
export const INITIAL_VOICE_STATE = { voicedAt: [], active: false, since: null, lastVoicedAt: null };

/**
 * One level sample, `voiced` when it is at voice level, at `now` (a monotonic time in ms). Returns
 * { state, events }: one VoiceDetected event when an episode starts, with how long the sound had
 * lasted by then.
 */
export function applyVoiceSample(state, voiced, now) {
  const recent = state.voicedAt.filter((time) => now - time < WINDOW_MS);
  const voicedAt = voiced ? [...recent, now] : recent;
  const lastVoicedAt = voiced ? now : state.lastVoicedAt;
  if (state.active) {
    const quiet = now - lastVoicedAt >= QUIET_TO_END_MS;
    return {
      state: quiet ? INITIAL_VOICE_STATE : { ...state, voicedAt, lastVoicedAt },
      events: [],
    };
  }
  if (voicedAt.length * VOICE_SAMPLE_MS < START_VOICED_MS) {
    return { state: { ...state, voicedAt, lastVoicedAt }, events: [] };
  }
  const since = voicedAt[0];
  return {
    state: { voicedAt, active: true, since, lastVoicedAt },
    events: [
      {
        eventType: "VoiceDetected",
        durationSeconds: Math.round((now - since + VOICE_SAMPLE_MS) / 1000),
      },
    ],
  };
}
