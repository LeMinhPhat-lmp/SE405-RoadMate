"""Offline comparison on manually labelled clips. Never used to dispatch SOS.

Each directory contains one rider's independent recordings, one event per file.
Run replay_crashes.dart first and pass the resulting JSON Lines file here.
"""
import argparse
import json
import math
from pathlib import Path
from statistics import mean, pstdev

from sklearn.ensemble import RandomForestClassifier
from sklearn.metrics import confusion_matrix
from sklearn.model_selection import LeaveOneGroupOut, cross_val_predict

POSITIVE = {"fall", "collision"}
NEGATIVE = {"normal", "pothole", "braking", "turn", "handling"}


def features(clip):
    """Use raw phone-frame invariant features independently of rule outputs."""
    rows = clip["samples"]
    accel = [r[2:] for r in rows if r[1] == "a"]
    if len(accel) < 25:
        raise ValueError("Insufficient accelerometer samples")
    g = [math.hypot(*a) / 9.81 for a in accel]
    spin = [math.hypot(*r[2:]) for r in rows if r[1] == "g"]
    speed = [r[2] for r in rows if r[1] == "s" and r[2] is not None]
    first, last = ([mean(v) for v in zip(*part)] for part in (accel[:25], accel[-25:]))
    return [
        min(g), max(g), pstdev(g), pstdev(g[-25:]),
        math.dist(first, last) / 9.81, mean(v >= 2.5 for v in g),
        max(spin, default=0), mean(spin or [0]), int(bool(spin)),
        max(speed, default=0), speed[-1] if speed else 0, int(bool(speed)),
    ]


def report(name, truth, predictions):
    tn, fp, fn, tp = map(int, confusion_matrix(truth, predictions, labels=[0, 1]).ravel())
    return dict(method=name, tp=tp, fp=fp, fn=fn, tn=tn,
                precision=tp / (tp + fp) if tp + fp else None, recall=tp / (tp + fn))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("replays", type=Path)
    args = parser.parse_args()
    x, y, groups, checks, automatic = [], [], [], [], []
    seen = set()
    for line in args.replays.read_text().splitlines():
        result = json.loads(line)
        path = Path(result["file"]).resolve()
        clip = json.loads(path.read_text())
        label = clip["label"]
        if label == "unverified":
            continue
        if path in seen or label not in POSITIVE | NEGATIVE or label != result["label"]:
            parser.error(f"Duplicate file or invalid label for {path}")
        seen.add(path)
        groups.append(str(path.parent))
        x.append(features(clip))
        y.append(int(label in POSITIVE))
        checks.append(int(bool(result["events"])))
        automatic.append(int(any(e["risk"] == "emergency" for e in result["events"])))
    if len(set(groups)) < 2 or any(
        len({g for g, target in zip(groups, y) if target == value}) < 2
        for value in (0, 1)
    ):
        parser.error("Need positive and negative examples from at least two riders each")
    model = RandomForestClassifier(
        n_estimators=100, min_samples_leaf=2, class_weight="balanced", random_state=405
    )
    predicted = cross_val_predict(model, x, y, groups=groups, cv=LeaveOneGroupOut())
    print(json.dumps(dict(clips=len(y), riders=len(set(groups)), results=[
        report("any_prompt", y, checks), report("auto_countdown", y, automatic),
        report("offline_random_forest", y, predicted),
    ]), indent=2))


if __name__ == "__main__":
    main()
