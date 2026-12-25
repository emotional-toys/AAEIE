# Emotional Learning Design (Supertoys Runtime)

This document defines the implementation plan for adaptive emotional learning in `interactive-toys`.

## Intent

When emotional mode is active, the runtime should:

1. detect the user's emotional state,
2. choose interaction behavior that can improve user mood over time,
3. learn from outcomes,
4. persist adaptation state per user/personality.

Goal: the bear becomes increasingly adapted to its primary user while staying bounded and safe.

## Current Runtime Baseline

Current code already provides useful building blocks:

- `emotionused` and `detectuseremotion` gating logic in `Program.cs`
- integrated emotion detection path (`DetectEmotionWithIntegratedRuntime(...)`)
- runtime loop entry points (`ProcessInput(...)`, `SpeakText(...)`)
- bounded runtime adaptation pattern via motorface autotune (`ApplyMouthAutoTuneEpisode(...)`)
- profile persistence pattern (`SaveMotorfaceRuntimeProfile(...)`, `LoadMotorfaceRuntimeProfile(...)`)

The new learning feature should follow the same bounded/adaptive style already used for motorface.

## Proposed Architecture

## 1) Sense

At each turn (or periodic sample window):

- capture user affect label (`happy|neutral|sad|...`)
- capture confidence score and timestamp
- capture lightweight interaction metrics (turn length, response latency, continuation)

If confidence is low, reduce learning weight for that sample.

## 2) State

Maintain a compact state vector for policy decisions:

- current user affect
- short trend (e.g., last 3-5 affect values)
- session engagement score
- recent strategy/action used
- bear personality (`Supertoy` or `Samantha`)

No high-dimensional model required for first implementation.

## 3) Action Policy (bounded)

Choose from a finite action set, for example:

- response tone: `comfort`, `neutral`, `playful`
- response pacing: `short`, `normal`, `expanded`
- encouragement intensity: `low`, `medium`, `high`

This is adaptation of *style*, not unconstrained generation.

## 4) Reward

Reward function should prioritize mood uplift and sustained engagement:

- positive reward when affect improves (e.g., sad -> neutral, neutral -> happy)
- small positive reward when engagement remains healthy
- penalty when affect worsens after an action

Use bounded reward range (e.g., `[-1.0, +1.0]`).

## 5) Learning Update

Use a lightweight online bandit/Q-style update similar to motorface autotune:

- epsilon-greedy action selection
- alpha learning-rate update
- optional decay to avoid hard lock-in

This keeps behavior explainable and debuggable for live tuning.

## 6) Persistence

Persist adaptation profile during runtime and load at startup:

- per user + personality key
- include policy values, episode counters, last action, and last reward
- autosave every N episodes and on clean exit

File location can mirror existing runtime profile persistence patterns.

## 7) Emotional Diagram

Repurpose/implement emotional diagram as a runtime observability artifact:

- timeline of detected affect over session
- selected adaptation action per turn
- reward trend and moving average
- optional daily summary snapshot for tuning

This is for explainability and tuning, not direct control.

## Safety and Boundaries

- never force adaptation when emotion confidence is low
- cap action magnitude and learning rate
- enforce conservative fallback policy when model state is sparse/corrupt
- keep adaptation reversible (reset command and profile backup)

## Suggested Integration Points

In `interactive-toys/Program.cs`:

- collect affect observations near `ProcessInput(...)`
- apply action policy before `SpeakText(...)`
- run reward update after response completion
- persist/load using same lifecycle hooks used by motorface profile save/load

This avoids introducing a second competing runtime loop.

## Proposed Data Model (first pass)

- `EmotionalLearningProfile`
  - `Version`
  - `UserName`
  - `Personality`
  - `Episodes`
  - `Epsilon`
  - `Alpha`
  - `ActionValues` (dictionary)
  - `LastAction`
  - `LastReward`
  - `RecentAffectHistory`
- `EmotionalObservation`
  - `Timestamp`
  - `DetectedAffect`
  - `Confidence`
  - `TurnLengthMs`
  - `EngagementScore`

## Implementation Phases

1. Add profile model + persistence layer.
2. Add bounded action policy and turn-level reward update.
3. Wire into `ProcessInput(...)` / `SpeakText(...)`.
4. Add runtime commands for status/reset/save/load.
5. Add diagram/log export for observability.
6. Live tune with your bench workflow and tighten bounds.

## Review Criteria Before Coding

- confirm action set vocabulary (`comfort/neutral/playful` or custom)
- confirm reward priorities (mood uplift vs engagement weighting)
- confirm confidence threshold behavior
- confirm persistence granularity (per user/per personality/per device)

## Behavioural Validation Status (2026-03-13)

Current automated validation in `animals-tests` includes emotional indication checks that validate pipeline health:

- training path executes across repeated seeds without exceptions
- training error remains finite and non-negative
- indication outputs are non-flat and structurally stable across runs
- required datasets (`learningdatasetseed`, `relationshipfile`) exist

This is a runtime integrity gate, not a full behavioral quality benchmark.

## Next Steps For Full Behavioural Validation

1. Define a labeled evaluation set.
- Build a fixed corpus of prompts with expected emotional outcomes (for example: soothe, uplift, neutral stability).
- Include user state + follow-up turn context so outcomes are measurable, not subjective.

2. Add offline metric evaluation.
- Compute metrics per build: mood-transition accuracy, uplift rate, regression-to-negative rate, confidence-calibrated precision/recall.
- Track by personality and by user-profile state.

3. Add deterministic replay tests in `interactive-toys-lab`.
- Replay fixed conversation traces and assert stable action-policy choices and reward updates.
- Fail CI on policy drift outside configured tolerances.

4. Add end-to-end runtime scenario tests.
- Script scenarios that exercise `detect -> act -> reward -> persist -> reload`.
- Verify profile persistence and post-restart behavioral continuity.

5. Add safety and boundary validation.
- Test low-confidence detection paths, sparse/corrupt profile recovery, and conservative fallback behavior.
- Assert rate limits and caps for adaptation magnitude.

6. Add longitudinal quality monitoring.
- Emit per-session summaries (uplift trend, negative-transition rate, fallback frequency).
- Use release gates that require no degradation versus the previous baseline.

## Implementation Status Matrix (2026-03-13)

This matrix captures what is currently implemented in code versus planned:

1. Labeled emotional evaluation set
- Status: not implemented.
- Notes: roadmap item only; no fixed labeled corpus is versioned yet.

2. Offline emotional quality metrics (accuracy/uplift/regression/precision-recall)
- Status: not implemented.
- Notes: no offline scoring pipeline currently computes these metrics per build.

3. Deterministic emotional replay assertions
- Status: not implemented.
- Notes: `interactive-toys-lab` replay tooling exists, but no automated emotional-policy assertion harness is wired.

4. End-to-end emotional scenario tests (`detect -> act -> reward -> persist -> reload`)
- Status: not implemented.
- Notes: runtime contains persistence and lifecycle hooks, but not a full automated E2E emotional validation suite.

5. Emotional safety/boundary validation tests (low confidence, corrupt profile fallback)
- Status: partially implemented.
- Notes: fallback behavior exists in runtime logic; dedicated automated emotional safety test coverage is still missing.

6. Longitudinal emotional quality monitoring and release gates
- Status: not implemented.
- Notes: no emotional-specific CI/release gating thresholds are currently enforced.

## Current Validation Coverage In Code

Automated validation currently present in `animals-tests`:

- emotional indication pipeline executes for multiple seeds
- training error is checked for finite, non-negative values
- output shape stability is asserted across runs
- non-flat output checks guard against degenerate constant-output behavior
- dataset prerequisites (`learningdatasetseed`, `relationshipfile`) are validated

This coverage is necessary as an integrity gate, but not sufficient for full behavioral validation quality claims.
