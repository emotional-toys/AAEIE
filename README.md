# AAEIE: Aeon Animals Emotional Interaction Engine

This repository collects emotion detection and emotional learning code from Henry Bear, together with a standalone viewer for its evidence bundles. The code is an experimental starting point for the open-source engine; it is not the complete Henry Bear runtime.

## Contents

- `src/voice/`: a WAV classifier trained from RAVDESS-style filenames. It uses six audio features and weighted k-nearest-neighbor voting; `Parser.cs` contains filename parsing helpers.
- `src/legacy/`: the fallback, threshold-based waveform detector and its WAV reader.
- `src/learning/`: keyword-based text detection, learning models and policy, profile storage, and evidence-bundle export. These types retain their original internal visibility and Henry Bear namespaces; this is a source extraction, not yet a standalone public API.
- `viewer/`: a CLI that converts an evidence bundle to an HTML report.
- `voice-cli/`: a voice detection utility adapted from the separate voice-emotion-detector project.
- `docs/emotional-learning-design.md`: the upstream design and validation notes, retained as historical context.

The voice detector and the text-based learning pipeline are separate in Henry Bear: the latter supplies the observations used in the exported evidence bundles. These heuristics and confidence scores are not validated measures of a person's emotional state. The upstream design notes identify a labeled evaluation set and quality metrics as outstanding work.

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

Omit `--input-file` to record from a Linux microphone using `arecord`; `--record-seconds 5` changes the default two-second recording. Run with `--help` for options. The classifier is rebuilt from the dataset each run and does not save a model. Henry Bear runtime integration is not included here.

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

The extracted files were copied from the local Henry Bear checkout at commit `f1b60c9d0a6ffa6c3114587ebddfa4b4ece81dde`. Original namespaces and copyright notices are preserved. Several files explicitly state that they are proprietary and all rights reserved; their presence here does not by itself establish permission to redistribute them under this repository's GPL-3.0 license. The rights holder should resolve those notices and confirm the intended license before publication or redistribution.

## Try it for the first time

1. Install the .NET 10 SDK and clone this repository. Open a terminal in its root directory.
2. On Linux, run `./setup.sh`. It builds the projects and runs tests that generate small audio samples; success ends with `All voice detector checks passed`. The first build restores NAudio from NuGet. Alternatively, run `dotnet run --project tests/VoiceDetector.Tests.csproj` directly.
3. For real audio, obtain the RAVDESS audio-only speech dataset (or another labeled dataset using the same filename convention), check its terms, and extract it to a directory. It is not downloaded by setup. Optionally run `./setup.sh /path/to/dataset` to check the directory exists.
4. Run `dotnet run --project voice-cli/VoiceDetector.csproj -- --train-dir /path/to/dataset --input-file /path/to/recording.wav`, replacing both paths with your own.
5. Look for `Predicted emotion:` in the output. Treat the result as an experimental estimate; a successful run does not establish accuracy.
