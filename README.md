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

### Server-relayed identities present on a relay view clock
Identities a client does not predict hold the state of the newest verified frame. They present on their own
`PredictionRelayViewClock`, a steady adaptive delay behind the estimated server tick (`relayViewTick`), with their view
samples keyed by the verified tick they came from, so frames the server or the network bunches still play evenly, and
they carry no misprediction to smooth. The unblended state of the newest view sample at or
before the presented tick is exposed (`viewAnchorTick` and its state) for presentation that must not be interpolated
field by field.

### The relay view delay is capped and view buffers hold it
The relay clock's delay is capped at 0.2 s: a server stall longer than that is a hold, where the view runs out of
samples and waits, instead of a delay the view carries for minutes afterwards. Every view buffer is sized for the view
clock's buffer and the relay clock's deepest delay, plus the anchor and the sample after the presented tick. A buffer
that overflows moves the view forward, the dropped sample becoming the anchor, so the view never blends from a state
older than everything it still holds.

### Batch simulation hook
An identity that returns an `IPredictionBatch` from `simulationBatch` is simulated together with the rest of its batch.
In each simulate pass the manager runs every member's modules and first-tick start, then calls the batch once, at the
position of its first member that simulates in that pass, and skips the members after it. The batch runs each member's
tick itself, so a group of identities can spread its work over worker threads and batched physics queries. No member's
result may depend on the order members are processed in. While the batch runs, anything spawned is attributed to one
member, as it is when an identity simulates alone.

### A verified frame the next queued frame replaces is decoded but not simulated
Every verified frame is decoded, because the next one is a delta on it. When the next frame is already queued,
simulating this one a tick forward and saving the result is wasted work: the next frame carries the server's own state
for its tick and overwrites both before anything reads them. Frames arrive together whenever the server or the network
bunches them, which is when a client can least afford a rollback and a simulation per frame.

### The view clock keeps a tick's pace when a frame runs several ticks
The view clock latches only the newest simulated tick in each rendered frame, but its interpolation buffer plays every
sample over exactly one tick. A frame that simulated two ticks therefore added one sample two ticks ahead, and the
presented tick covered both in one tick's time: every predicted identity's view, and anything following it, stepped
forward at double speed for that moment whenever a frame took longer than a tick. The ticks a frame skipped are now
added as samples of their own, so the presented tick advances at real time. A gap longer than the buffer holds is a
stall and is still taken in one step. On a frame that skipped, the view sits up to one tick further behind the
prediction tick.
