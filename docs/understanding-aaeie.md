# Understanding AAEIE

AAEIE is an experimental collection of tools for exploring how an interactive companion might respond to emotional cues. It can classify features of a voice recording, make a simple estimate from text, suggest an interaction style, and produce a report of what happened. It originated in work on Henry Bear; this repository is not the complete Henry Bear application.

The central distinction is between an **observation** and a person's actual feelings. AAEIE records labels produced by simple algorithms. A label such as `happy` is an estimate based on the input and the available training data, not a direct measurement of emotion, a diagnosis, or proof of how someone feels.

## The pieces working together

```text
Labeled WAV files ──→ voice classifier ──→ voice observation ──┐
                                                               │
User text ──────────→ keyword tracker ──→ text observation ────┤
                                                               ↓
                                                 Session and suggested action
                                                               ↓
                                          Evidence bundle: JSON, CSV, SVG, hashes
                                                               ↓
                                                 Viewer: HTML report
```

The voice and text detectors are separate. A session can contain observations from either source, but it does not combine them into a single, more certain judgment. By default the voice command creates a fresh session per invocation; `--session-file` resumes one across invocations, and a developer can use the `EmotionSession` API for a longer session.

## How a voice becomes a label

The voice utility needs a directory of labeled WAV recordings. It expects RAVDESS-style names: seven parts separated by hyphens, with the third part identifying the emotion. For example, `03-01-03-01-01-01-01.wav` carries the `03` label, which this classifier maps to `happy`. The recognized labels are neutral, calm, happy, sad, angry, fearful, disgust, and surprised. The recordings are training examples, not rules that establish how every person expresses those emotions.

The classifier reads the recordings and summarizes each using six audio features: root mean square amplitude, peak amplitude, zero-crossing rate, mean absolute amplitude, standard deviation, and duration. It scales those features using the training set. For a new WAV, it finds up to seven nearby training examples and uses a distance-weighted vote to choose a label. It returns a label, not a calibrated probability or confidence score.

Here, “training” means preparing and keeping those examples in memory; no trained model is saved. The CLI repeats this work each time it runs. The dataset is not included in this repository. Microphone capture uses Linux `arecord`; providing an existing WAV avoids the microphone requirement.

Voice, recording equipment, background noise, language, context, and the people represented in the dataset can all affect a result. In particular, a classifier built from acted recordings may behave differently on everyday speech. The README reports the current held-out-speaker results on RAVDESS; they do not establish accuracy on everyday speech or a new population.

## How text is handled

The text tracker counts simple positive and negative keyword matches and returns `Happy`, `Sad`, or `Neutral`. It assigns a heuristic confidence and estimates engagement from features such as message length and whether it contains a question. These numbers come from rules in the code; they are not validated measures of confidence or engagement.

This approach is easy to inspect, but it does not reliably understand context, negation, sarcasm, or the meaning of a conversation. For example, the presence of the word “happy” does not guarantee that the speaker is happy.

## Sessions, suggestions, and learning

An observation records a time, source, label, and any available confidence and engagement values. A session uses observations to suggest an action from `neutral`, `comfort`, `playful`, or `coach`. A suggestion is not automatically executed: an application must decide whether to use it. It should call `ConfirmActionApplied()` only after it has actually applied the most recent suggestion.

Voice observations currently have no confidence or engagement value, so they receive a neutral suggestion and do not update the learning policy. For eligible text observations, the runtime may make different suggestions, including through random exploration. The text confidence and engagement thresholds are part of the experimental policy, not evidence that the underlying label is correct.

A reward is a numerical heuristic the policy uses to update an action value; it is **not** a measurement of wellbeing. An update requires a confirmed preceding action, eligible consecutive observations, and matching sources. The reward appears on the later observation's row and refers to the preceding confirmed action. An unconfirmed suggestion, a switch between voice and text, or an observation without the required values does not produce an update. Even when a reward is computed, a later label cannot prove that the earlier action caused a change.

The session retains up to 300 recent turn records. `Save(path)` and `Load(path)` preserve its profile, pending action, and confirmation state across runs; the CLI exposes this through `--session-file`. Exporting a bundle produces a separate snapshot. Session files are not encrypted by the application, and concurrent writers to one file are not supported.

## What the evidence bundle contains

When requested, export creates a new directory containing:

| File | Purpose |
| --- | --- |
| `evidence.json` | Session summary, action values, counts, and recorded observations. |
| `timeline.csv` | A row for each recorded observation, including its source, suggestion, action status, and reward when present. |
| `diagram.svg` | A visual timeline of the observations and suggestions. |
| `manifest.sha256.json` | Hashes of the three exported files for checking whether their contents match the manifest. |

The viewer reads these files and creates `viewer-report.html`, including a timeline, summary, and diagram. In newer bundles an unavailable value is blank in CSV and shown as unavailable in the report. Older bundles can lack source and action-status fields; the viewer marks these as unknown. In strict mode the viewer checks the manifest entries it is given, but a matching manifest does not prove who created the bundle or whether every required file was listed. Open only trusted bundles: the viewer embeds the supplied SVG in the HTML report.

Bundles can contain user names, timestamps, labels, and interaction metadata. Treat them as potentially sensitive, choose a suitable location, and obtain consent before recording or sharing. The voice CLI deletes its temporary microphone recording after processing, but supplied WAV files and exported reports remain where they were stored.

## A first end-to-end run

The tests provide a small proof without a dataset or microphone:

```bash
./setup.sh
```

They generate synthetic WAV files, train the classifier, produce an evidence bundle, and check the viewer, along with several error and legacy-bundle cases. A passing test demonstrates that the pieces work together; it does not establish real-world detection accuracy.

For a real WAV, obtain and extract a suitable labeled dataset, then run:

```bash
dotnet run --project voice-cli/VoiceDetector.csproj -- \
  --train-dir /path/to/dataset \
  --input-file /path/to/recording.wav \
  --evidence-dir ./artifacts/emotion-evidence
```

Copy the printed bundle path into the viewer command:

```bash
dotnet run --project viewer/EmotionEvidence.Viewer.csproj -- --bundle /path/to/bundle --strict
```

Open the resulting `viewer-report.html`. The voice-only run should show the predicted label, a neutral suggested action that was not applied, and unavailable confidence and reward values. A run against a file used for training is useful for checking the pipeline but is not an independent evaluation.

## Where development is still needed

The first actor-disjoint evaluation on RAVDESS is reported in the README. A substantive next step is evaluation with labeled, held-out speakers and conditions representative of the intended use. That means defining a suitable dataset and its permissions, separating training from evaluation, measuring results across relevant groups and recording conditions, and investigating errors before relying on predictions. Confidence would need its own calibration and evaluation; the current voice classifier has none.

Further engineering could add stronger session management, explicit consent and retention controls, improved audio processing, and better handling of mixed observations. Any such work should preserve the distinction between an observed input, an algorithmic estimate, a suggestion, an action actually taken, and an outcome.

For the code map and licensing notices, see the [README](../README.md). The [upstream emotional-learning design](emotional-learning-design.md) is historical context; its proposed items should not be assumed to be implemented here.
