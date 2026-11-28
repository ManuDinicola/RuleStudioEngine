# Rule Studio demo video

[rule-studio-demo.webm](rule-studio-demo.webm): 1920x1080, VP9 video and Opus audio, about three and a half minutes,
with an English voice-over and captions. All data is fictitious.

It shows a real run of the product on the Docker Compose stack. Three things are added for the viewer: the mouse
pointer, which a headless browser does not draw; the operator list of a condition, opened in place for the same
reason; and the panel for the engine calls, since the engine has no screen. That panel holds the real status and
three members of the real answer; `...` marks the rest.

The voice is synthetic: [Kokoro](https://github.com/hexgrad/kokoro) (model Kokoro-82M, voice `af_heart`), run on the
recording computer. The narration is not sent to any service.

## How to record it again

You need Docker, Node 24, the packages of [the end-to-end tests](../../tests/RuleStudio.Web.E2E/README.md), and two
tools that are **not** dependencies of the project. Keep them in a folder outside the repository.

- ffmpeg with libvpx, libopus and libass, from a build that [ffmpeg.org](https://ffmpeg.org/download.html) links to
  (recorded with the 9.1 "essentials" build of gyan.dev).
- For the voice, Python 3.12 with its own virtual environment: `python -m venv <tools>/venv`, then
  `<tools>/venv/Scripts/python -m pip install kokoro==0.9.4 soundfile==0.14.0`. The first run downloads the model and
  the voice from Hugging Face (`hexgrad/Kokoro-82M`) and the spaCy English model `en_core_web_sm` from the releases of
  spaCy on GitHub. Set `HF_HOME` to a folder in `<tools>` to keep the model there. After that, `HF_HUB_OFFLINE=1`
  works without a network.

In `tests/RuleStudio.Web.E2E`, in a POSIX shell such as Git Bash. `DEMO_WORK` is the folder the three steps share; set
it to the same value for all three, or leave it unset (then it is `rule-studio-demo` in the temporary folder).

```sh
export DEMO_WORK=<a folder outside the repository>
export HF_HOME=<tools>/hf

# 1. The voice: one WAV file per step, and their lengths. The recording takes its timing from them.
<tools>/venv/Scripts/python -I "$(pwd -W)/demo/voice.py" "$(pwd -W)/demo/narration.json" "$DEMO_WORK/audio"

# 2. The pictures. Starts a stack of its own, which must be new, records, and removes it.
E2E_PROJECT=rs-demo STUDIO_PORT=15350 FOUR_EYES_PORT=15351 ENGINE_PORT=18350 npm run demo

# 3. The video, with the captions below the pictures.
FFMPEG=<path to ffmpeg> node demo/assemble.mjs
```

On Linux or macOS the Python is `<tools>/venv/bin/python` and the paths need no `pwd -W`; this was recorded on Windows
only. Without step 1, or after removing `$DEMO_WORK/audio`, the video is silent and keeps its captions. `DEMO_CRF`
(default 32) trades size for sharpness: higher is smaller. `DEMO_VOICE` picks another Kokoro voice.

The storyline is in `demo/walkthrough.spec.ts`; the words are in `demo/narration.json`. Each step lasts at least as
long as its narration. After changing either, run all three steps again and watch the result.

## Narration script

| Step | Caption | Voice-over |
|---|---|---|
| 1 | Rule Studio: build decision rules visually. All data is fictitious. | This is Rule Studio. Here you build decision rules visually, for a rules engine written in C sharp. All the data in this demo is made up. |
| 2 | 1. Create the rule set "Loan eligibility" | We start on the list of rule sets, and create a new one, called loan eligibility. It uses the loan application schema, which says what data the rules can read. |
| 3 | 2. Create the condition "Applicant is an adult": no code needed | Next, a reusable condition, built without code: applicant is an adult. We pick the applicant's age. It's a number, so only number operators are offered. Age, greater than or equal to eighteen. |
| 4 | 3. Drag rules and AND, OR and NOT gates onto the canvas | Back in our rule set, we drag blocks from the palette onto the canvas: our new condition, three rules written in C sharp, and the logic gates, AND, OR and NOT. |
| 5 | 4. Connect the blocks into one decision | Auto layout tidies things up. Then we connect the blocks. Country and guarantor feed the OR gate, so one of them is enough. Is blacklisted goes through NOT. All three branches meet in AND, which feeds the decision. |
| 6 | 5. Fix a problem: set the list of accepted countries | The problems tab shows what is still wrong. The country rule needs its list of countries. We select it, and add Belgium, Luxembourg and the Netherlands. The error is gone. Only a warning is left: there is no test case yet. |
| 7 | The whole diagram, as a formula | The formula tab reads the whole diagram back in one line. We save the draft. |
| 8 | 6. Test run: green is satisfied, red is not | Now a test run. We paste a made-up application, and run it. Green blocks are satisfied, red ones are not. Hovering over a red rule tells us why. Here, France is not on the list. The guarantor still makes the decision true. |
| 9 | Save the run as a test case, checked before every publish | We keep this run as a test case. Every test case has to pass before a version can be published. |
| 10 | 7. Publish version 1 | We publish, with a short comment. This becomes version one. |
| 11 | 8. Call the engine: the new version is live, no restart | The engine picks it up within seconds, without a restart. This is a real call to its evaluation API. An applicant from the Netherlands, without a guarantor, is accepted by version one. |
| 12 | 9. Change the rule and publish version 2 | The policy changes: the Netherlands are no longer accepted. We remove them from the list, and publish version two. |
| 13 | The engine now answers with version 2 | The very same call is now answered by version two, and the decision is false. |
| 14 | 10. Compare two versions | In the version history, we can compare versions. The two formulas are shown word by word, so the difference stands out. |
| 15 | 11. Retire version 2 to roll back | To roll back, we retire version two, and say why. Version one is active again. |
| 16 | Rolled back: the engine serves version 1 again | And the engine is back on version one. The same applicant is accepted again. |
| 17 | 12. C# rules are locked: only their parameters can be set | Rules written in C sharp are locked. In Rule Studio you can read what they do, and set their parameters, but you cannot change their logic. |
| 18 | 13. Version history keeps every version, also retired ones | The version history keeps every version, including the retired one, with its comment. |
| 19 | 14. Audit log: who changed what, and when | Finally, the audit log records who changed what, and when. Test data is never recorded there. |
| 20 | Rule Studio: build, test, publish and roll back | That's Rule Studio. Build rules visually, test them, publish them, and roll back safely. |
