"""Generate FSRS golden vectors from the pinned py-fsrs (ADR-0012).

The C# port in src/Deutschtrainer.Domain/Fsrs must reproduce these values. Regenerate only when the pinned
py-fsrs version changes (see README.md); CI never runs this script.
"""

import json
import random
import sys
from datetime import datetime, timedelta, timezone
from importlib.metadata import version

from fsrs import Card, Rating, Scheduler

SEED = 20261223
SEQUENCES_PER_CONFIG = 8
STEPS_PER_SEQUENCE = 25
START = datetime(2026, 1, 1, 8, 0, 0, tzinfo=timezone.utc)

CONFIGS = {
    "default": {},
    "retention-0.85": {"desired_retention": 0.85},
    "no-steps": {"learning_steps": (), "relearning_steps": ()},
    "three-steps": {
        "learning_steps": (timedelta(minutes=1), timedelta(minutes=5), timedelta(minutes=30)),
        "relearning_steps": (timedelta(minutes=5), timedelta(minutes=20)),
    },
    "max-interval-100": {"maximum_interval": 100},
    "custom-parameters": {
        "parameters": (
            0.1456, 0.4186, 1.1104, 4.1315, 5.2417, 1.3098, 0.8975, 0.0010, 1.5674, 0.0567, 0.9661,
            2.0275, 0.1592, 0.2446, 1.5071, 0.2272, 2.8755, 1.234, 0.56789, 0.1437, 0.2,
        ),
        "desired_retention": 0.85,
        "maximum_interval": 3650,
    },
}


def iso(dt):
    return dt.isoformat().replace("+00:00", "Z") if dt else None


def next_review_time(rng, card):
    """On time, late, early or same day, at whole-second resolution."""
    kind = rng.random()
    if kind < 0.45:
        return card.due
    if kind < 0.75:
        return card.due + timedelta(days=rng.randint(1, 30), seconds=rng.randint(0, 86399))
    if kind < 0.90 and card.last_review is not None:
        span = max(int((card.due - card.last_review).total_seconds()), 1)
        return card.last_review + timedelta(seconds=rng.randint(1, span))
    return (card.last_review or card.due) + timedelta(minutes=rng.randint(1, 600))


def main():
    rng = random.Random(SEED)
    configs = []
    for name, kwargs in CONFIGS.items():
        scheduler = Scheduler(enable_fuzzing=False, **kwargs)
        sequences = []
        for _ in range(SEQUENCES_PER_CONFIG):
            card = Card(card_id=1, due=START)
            steps = []
            for _ in range(STEPS_PER_SEQUENCE):
                rating = rng.choices(list(Rating), weights=(2, 2, 5, 1))[0]
                at = next_review_time(rng, card)
                retrievability = scheduler.get_card_retrievability(card, at)
                card, _ = scheduler.review_card(card, rating, at)
                steps.append({
                    "rating": int(rating),
                    "reviewedAt": iso(at),
                    "retrievabilityBefore": retrievability,
                    "state": int(card.state),
                    "step": card.step,
                    "stability": card.stability,
                    "difficulty": card.difficulty,
                    "due": iso(card.due),
                })
            sequences.append({"start": iso(START), "steps": steps})

        configs.append({
            "name": name,
            "parameters": list(scheduler.parameters),
            "desiredRetention": scheduler.desired_retention,
            "learningStepsSeconds": [int(s.total_seconds()) for s in scheduler.learning_steps],
            "relearningStepsSeconds": [int(s.total_seconds()) for s in scheduler.relearning_steps],
            "maximumInterval": scheduler.maximum_interval,
            "sequences": sequences,
        })

    json.dump({"pyFsrsVersion": version("fsrs"), "seed": SEED, "configs": configs}, sys.stdout, indent=1)
    sys.stdout.write("\n")


if __name__ == "__main__":
    main()
