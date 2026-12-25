![A person speaks to a listening companion bear as sound waves become colorful emotional signals and an evidence graph.](docs/images/emotional-interaction-banner.jpg)

# AAEIE: Aeon Animals Emotional Interaction Engine

This repository collects emotion detection and emotional learning code from Henry Bear, together with a standalone viewer for its evidence bundles. The code is an experimental starting point for the open-source engine; it is not the complete Henry Bear runtime.

New to the project? Start with [Understanding AAEIE](docs/understanding-aaeie.md) for a walkthrough of the pipeline, its evidence reports, and its current limitations.

## Contents

- `src/voice/`: a WAV classifier trained from RAVDESS-style filenames. It uses six audio features and weighted k-nearest-neighbor voting; `Parser.cs` contains filename parsing helpers.
- `src/legacy/`: the fallback, threshold-based waveform detector and its WAV reader.
- `src/learning/`: keyword-based text detection, learning models and policy, profile storage, evidence-bundle export, and the public `AAEIE.EmotionSession` API.
- `viewer/`: a CLI that converts an evidence bundle to an HTML report.
- `voice-cli/`: a voice detection utility adapted from the separate voice-emotion-detector project.
- `evaluation/`: a speaker-held-out voice evaluation utility.
- `integrations/henry-bear/`: an optional Henry Bear voice-evidence integration and setup instructions.
- `docs/emotional-learning-design.md`: the upstream design and validation notes, retained as historical context.

The voice detector and the text-based learning pipeline are separate in Henry Bear: the latter supplies its existing learning observations. An optional integration records voice labels in AAEIE sessions without changing the existing learning policy. These heuristics and confidence scores are not validated measures of a person's emotional state.

## Behavioral fitness and accuracy

| Measure | Current result | Meaning |
| --- | --- | --- |
| Voice label accuracy | **32.01%** (461/1,440) | Four actor-disjoint folds on the local RAVDESS audio-only speech dataset, evaluated 25 December 2026. |
| Macro recall | **31.12%** | Average of the eight per-label recall values; each label receives equal weight. |
| Behavioral workflow | **Passing** | Synthetic tests cover classification, source and confidence handling, session restart, evidence export, viewer compatibility, and actor-disjoint evaluation. This is not a coverage or accuracy percentage. |
| Real-world accuracy | **Not established** | The evaluation uses acted, scripted speech; it does not establish accuracy for everyday speech, other populations, or deployment conditions. |

Per-label recall: neutral 17.71%, calm 51.04%, happy 21.88%, sad 21.88%, angry 47.92%, fearful 19.79%, disgust 38.02%, and surprised 30.73%. Recall is the share of recordings with that dataset label that the classifier labeled correctly. The [evaluation report](docs/evaluations/ravdess-speaker-held-out-2026-12-25.json) includes the split, per-actor results, precision, and confusion matrix. These figures are experimental dataset-label agreement, not a measure of a person's actual emotional state.

Reproduce the four-fold evaluation with `dotnet run --project evaluation/VoiceEvaluation.csproj -- /path/to/ravdess /path/to/new-report.json`. The report path must not already exist. The dataset remains external. Repeat evaluation on independent, representative data before drawing deployment conclusions.

## Build

Requires the .NET 10 SDK. The source library depends on NAudio 2.1.0.

```bash
dotnet build src/AAEIE.csproj
dotnet build voice-cli/VoiceDetector.csproj
dotnet build viewer/EmotionEvidence.Viewer.csproj
```

## Voice detection

The utility trains an in-memory classifier from a directory of labeled WAV files with RAVDESS-style names, then classifies an input file:

```bash
dotnet run --project voice-cli/VoiceDetector.csproj -- --train-dir /path/to/datasets --input-file /path/to/sample.wav
```

Omit `--input-file` to record from a Linux microphone using `arecord`; `--record-seconds 5` changes the default two-second recording. Run with `--help` for options. The classifier is rebuilt from the dataset each run and does not save a model. See [Henry Bear integration](integrations/henry-bear/README.md) for the optional connection to its voice runtime.

Add `--evidence-dir /path/to/output` to export the prediction as an evidence bundle. The command prints its path; pass that path to the viewer below to generate the report. Use `--session-file /path/to/session.json` to save a session and resume it on later invocations. Without it, each invocation creates a fresh session. The CLI never executes its suggested action; session files can contain sensitive metadata and should be protected. Concurrent writers to one session file are not supported.

Applications can build multi-observation sessions using `AAEIE.EmotionSession`: call `ObserveVoice(label)` or `ObserveText(input)`, optionally call `ConfirmActionApplied()` only after actually applying the suggested action, then call `Export(outputDirectory)`. `Save(path)` and `Load(path)` preserve observations, policy values, and any pending action. The label and source remain distinct. A voice observation has no calibrated confidence or engagement score, so it suggests a neutral action and never triggers a policy update. The text confidence and reward are heuristics, not validated measures. A reward requires a confirmed preceding action and eligible consecutive observations from the same source; it is recorded on the later observation and does not establish causation.

The separate local `voice-emotion-detector/datasets` directory contains 1,440 WAV files suitable for development, but is not bundled here. Verify the dataset's own terms before redistributing it. A prediction on a file included in the training set is a functionality check, not an accuracy evaluation.

Run the self-contained workflow and error checks with `dotnet run --project tests/VoiceDetector.Tests.csproj`. They generate synthetic WAV files, train the classifier, and exercise the CLI without external training data or microphone access. These checks do not measure emotion recognition accuracy.

## Viewer

The viewer expects a bundle containing `evidence.json`, `timeline.csv`, and `diagram.svg`, with an optional `manifest.sha256.json`.

```bash
dotnet run --project viewer/EmotionEvidence.Viewer.csproj -- --bundle /absolute/path/to/bundle
```

Use `--out /absolute/path/report.html` to choose the output, or `--strict` to require matching manifest entries. The default output is `viewer-report.html` inside the bundle. Only open bundles from trusted sources: their SVG is embedded directly in the report, and the manifest is not an authenticity guarantee.

On Linux, `./viewer/build-and-open.sh /absolute/path/to/bundle` builds, verifies in strict mode, and opens the report. `--latest [bundle-root]` selects the most recently modified bundle; its default root is `artifacts/emotion-evidence` in this repository.

## Source and notices

Copyright © 2018–2026 Cartheur Research B.V. The code in this repository is licensed under the [GNU General Public License, version 3 only](LICENSE) (`GPL-3.0-only`).

Some source files were copied from the local Henry Bear checkout at commit `f1b60c9d0a6ffa6c3114587ebddfa4b4ece81dde`; their original copyright attribution and namespaces are retained. External dependencies and datasets have their own licensing terms and are not relicensed by this repository.

## Try it for the first time

1. Install the .NET 10 SDK and clone this repository. Open a terminal in its root directory.
2. On Linux, run `./setup.sh`. It builds the projects and runs tests that generate small audio samples; look for `All voice detector checks passed`. The first build restores NAudio from NuGet. Alternatively, run `dotnet run --project tests/VoiceDetector.Tests.csproj` directly.
3. For real audio, obtain the RAVDESS audio-only speech dataset (or another labeled dataset using the same filename convention), check its terms, and extract it to a directory. It is not downloaded by setup. Optionally run `./setup.sh /path/to/dataset` to check the directory exists.
4. Run `dotnet run --project voice-cli/VoiceDetector.csproj -- --train-dir /path/to/dataset --input-file /path/to/recording.wav --evidence-dir ./artifacts/emotion-evidence`, replacing the input paths with your own.
5. Look for `Predicted emotion:` and `Evidence bundle:` in the output. Run `dotnet run --project viewer/EmotionEvidence.Viewer.csproj -- --bundle /path/from/output --strict` and open the resulting `viewer-report.html`. Treat the label as an experimental estimate; a successful run does not establish accuracy.
