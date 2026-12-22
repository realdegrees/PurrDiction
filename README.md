# PurrDiction (fork)

A fork of [PurrDiction](https://github.com/PurrNet/PurrDiction) that carries the patches below on top of upstream. Each
patch is one commit on `dev`, the fork's only branch, and is rebased onto upstream when the fork follows a new upstream
version. Nothing here is sent upstream.

## Install

```bash
https://github.com/realdegrees/PurrDiction.git?path=/Assets/PurrDiction#<commit>
```

Pin a commit of `dev` rather than the branch, so every machine and build resolves the same code.

## Patches

### The unblended view anchor state is exposed
A view buffer presents the lerp between the newest sample at or before the presented tick (its anchor) and the next
one. `TryGetViewAnchorState` returns the anchor's state unblended, beside the existing `viewAnchorTick`, for
presentation that must not be interpolated field by field: discrete state such as a phase, an action id or a counter
reads as one coherent sample instead of a mix of two.

### The relayed view sits at most 0.2 s behind its newest sample, and view buffers hold that depth
Relayed identities present `relayViewOffset` ticks behind the view clock, an offset that follows the largest lag of a
recent window. After a spike the window keeps that lag for its full length, so the offset sat far past the current lag
and the view needed more samples than its buffer kept: the buffer dropped its oldest pending sample while the anchor
stayed where it was, and the view froze on a stale state. The offset now never exceeds the current lag by more than
0.2 s, every view buffer is sized for the larger of the view clock's buffer and that depth, plus the anchor and the
sample after the presented tick, and a buffer that overflows moves the view forward, the dropped sample becoming the
anchor, so the view never blends from a state older than everything it still holds.

### Batch simulation hook
An identity that returns an `IPredictionBatch` from `simulationBatch` is simulated together with the rest of its batch.
In each simulate pass the manager runs every member's modules and first-tick start, then calls the batch once, at the
position of its first member that simulates in that pass, and skips the members after it. The batch runs each member's
tick itself, so a group of identities can spread its work over worker threads and batched physics queries. No member's
result may depend on the order members are processed in. While the batch works on a member (`EnterSpawnCreatorScope`),
anything spawned is attributed to that member and lag-compensated queries describe its owner's screen, as when an
identity simulates alone.

### A verified frame the next queued frame replaces is decoded but not simulated
Every verified frame is decoded, because the next one is a delta on it. When the next frame is already queued,
simulating this one a tick forward, saving the result and capturing its relayed colliders is wasted work: the next frame
carries the server's own state for its tick and overwrites all of it before anything reads it. Frames arrive together
whenever the server or the network bunches them, which is when a client can least afford a rollback and a simulation
per frame.

### The view clock keeps a tick's pace when a frame runs several ticks
The view clock latches only the newest simulated tick in each rendered frame, but its interpolation buffer plays every
sample over exactly one tick. A frame that simulated two ticks therefore added one sample two ticks ahead, and the
presented tick covered both in one tick's time: every predicted identity's view, the relayed views presented behind it,
and anything following them stepped forward at double speed for that moment whenever a frame took longer than a tick.
The ticks a frame skipped are now added as samples of their own, so the presented tick advances at real time. A gap
longer than the buffer holds is a stall and is still taken in one step. On a frame that skipped, the view sits up to one
tick further behind the prediction tick.

### A client keeps the predicted world when its connection ends, if its rules keep spawned objects
PurrNet despawns every scene object when a client's connection ends, whatever `cleanupSpawnedObjects` says, and
re-creates it from its scene default, so the prediction manager's despawn destroyed every predicted identity in that
frame. A pure client whose network rules keep spawned objects now keeps the simulated world instead, frozen where the
session left it: the manager stops ticking and keeps its systems, as it already does through a promotion to host. If
the manager spawns again with a kept world, it cleans that world up first; a transfer to a new server and a host's own
shutdown clean up as before.

### Missing input drops presses and lets go after the repeat limit
When a client's input for a tick had not arrived, the server wrote the last received input again, unchanged and for as
long as the gap lasted: a single press fired again on every missing tick, and a client that stopped sending kept walking
until it disconnected. The repeated input now goes through `ModifyExtrapolatedInput`, where a game clears its presses,
and after `_repeatInputFactor`'s number of ticks it becomes the default input. An owner that skips ticks when it moves
its lead ahead predicts them by the same rule. This was an upstream bug. Upstream fixed the repeated presses after 1.5,
in 2b116866, which this patch takes over, but it removed the limit on the server. When following a version that has
that commit, only the limit is left to carry.
