# FSRS golden vectors

`generate.py` runs the pinned py-fsrs (`requirements.txt`) on randomised but seeded review sequences
(on-time, late, early and same-day reviews) under several scheduler configurations, with fuzzing off.
The output is committed as `tests/Deutschtrainer.Domain.UnitTests/Fsrs/fsrs-golden-vectors.json`, and
`FsrsGoldenVectorTests` asserts that the C# port reproduces every state, step, stability, difficulty and due date.
See ADR-0012.

Regenerate only when the pinned py-fsrs version changes (then also update the version comment in
`FsrsScheduler.cs`). No local Python is needed, only Docker Desktop (running). From the repository root:

```bash
docker run --rm -v "$(pwd)/tools/fsrs-golden:/work:ro" -w /work python:3.12-slim \
  sh -c "pip install -q --root-user-action=ignore -r requirements.txt && python generate.py" \
  > tests/Deutschtrainer.Domain.UnitTests/Fsrs/fsrs-golden-vectors.json
```

In Git Bash, prefix the command with `MSYS_NO_PATHCONV=1` so `/work` is not rewritten into a Windows path.
