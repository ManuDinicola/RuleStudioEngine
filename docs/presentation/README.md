# Rule Studio presentation

- [rule-studio.pptx](rule-studio.pptx): 21 slides in editable PowerPoint shapes. The narration is in the speaker
  notes. The slides have no animations.
- [rule-studio-presentation.mp4](rule-studio-presentation.mp4): the narrated video, 1920x1080, with English subtitles
  that you can turn on.

It covers what is inside, how the context, rules, conditions and pipelines are defined, how Rule Studio is used, and
what is not built or not tested. All data is fictitious. To see the product itself in use, watch the
[demo video](../demo/README.md).

The video is **not** a recording of PowerPoint. `source/deck.mjs` describes each slide once; `source/render.mjs` makes
both the PowerPoint file and the pictures of the video from it, in a browser. Text can therefore wrap a little
differently in PowerPoint than in the video. In the video, parts of a slide appear as the voice reaches them. A change
made in PowerPoint does not change the video.

The voice is synthetic: [Kokoro](https://github.com/hexgrad/kokoro) (model Kokoro-82M, voice `af_heart`), run on the
computer that builds the video. The narration is not sent to any service.

## Build it again

You need Node 24, the packages of the [end-to-end tests](../../tests/RuleStudio.Web.E2E/README.md) (for the browser),
and ffmpeg and the voice environment described for the [demo video](../demo/README.md#how-to-record-it-again). In a
folder outside the repository, also run `npm install pptxgenjs@4`. None of these are dependencies of the project.

In `docs/presentation/source`, in a POSIX shell such as Git Bash:

```sh
export PRESENTATION_WORK=<a new folder outside the repository>
export PPTX_TOOLS=<the folder with pptxgenjs>
export FFMPEG=<path to ffmpeg>
export HF_HOME=<tools>/hf

node render.mjs pptx     # the PowerPoint file
node render.mjs frames   # one picture per step; also reports text that does not fit its box
<tools>/venv/Scripts/python -I "$(git rev-parse --show-toplevel)/tests/RuleStudio.Web.E2E/demo/voice.py" \
  "$PRESENTATION_WORK/narration.json" "$PRESENTATION_WORK/audio"
node render.mjs video    # the MP4
```

`DEMO_VOICE` picks another Kokoro voice. Optionally, set `APPLY_THEME` to a module that exports
`applyTheme(file, theme)` to turn the main colours into PowerPoint theme colours; without it they are fixed colours.
