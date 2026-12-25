# AAEIE v0.1.0 — Experimental API and evidence workflow

**Status:** Proposed release; not yet tagged or published.  
**Baseline:** `912894642c5f29ee4cc6cacd5d64db93a6794ba8bb8a6da7705ddc11a44cb75f`  
**Assessment date:** 25 December 2026

This first release captures a working, experimental starting point for the Aeon Animals Emotional Interaction Engine. It brings together voice classification, text-based emotional learning, durable sessions, and evidence reporting. It is not the complete Henry Bear runtime.

## What's included

- A WAV voice classifier trained in memory from a directory of RAVDESS-style labeled files, plus a command-line utility.
- A text-based learning pipeline and the `AAEIE.EmotionSession` API for observations, action confirmation, session persistence, and evidence export.
- An evidence viewer that renders an exported bundle as an HTML report, with optional strict manifest checking.
- A speaker-held-out voice evaluation utility and a recorded RAVDESS evaluation.
- An optional Henry Bear voice-evidence integration, setup instructions, and synthetic workflow checks.

See the [README](README.md) for requirements, installation, usage, and the boundaries of each component. The RAVDESS dataset is external and is not included in this repository.

## Validation and limitations

At the baseline above, the library, voice CLI, viewer, and evaluation projects built with zero warnings and errors. The self-contained synthetic workflow checks passed, covering classification, session persistence, evidence export, viewer compatibility, and the evaluation workflow. These checks establish workflow behavior; they do not measure real-world emotion recognition accuracy.

The recorded four-fold actor-disjoint evaluation on 1,440 RAVDESS audio-only speech recordings achieved **32.01% label accuracy** and **31.12% macro recall**. The [evaluation report](docs/evaluations/ravdess-speaker-held-out-2026-12-25.json) contains the split, per-label and per-actor results, and confusion matrix. RAVDESS uses acted, scripted speech, so this result does not establish accuracy for everyday speech, other populations, or deployment conditions.

Voice labels, text heuristics, confidence values, and rewards are experimental and are not validated measures of a person's emotional state. The CLI suggests actions but does not execute them. Voice observations do not trigger policy updates. Session files may contain sensitive metadata and should be protected; concurrent writers to a session file are not supported. Open evidence bundles only from trusted sources because the viewer embeds their SVG directly; the manifest does not prove authenticity.

## Release preparation

Before publishing this proposed release:

1. Add explicit version metadata and prepare the `v0.1.0` tag for the final release commit.
2. Add CI to build the projects and run the synthetic workflow checks, and confirm it passes.
3. Review these notes against the final commit and publish them with the release.

The code is licensed under [GPL-3.0-only](LICENSE). Dependencies and external datasets have their own terms.
