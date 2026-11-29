using System;
using System.Collections.Generic;

namespace PurrNet.Prediction
{
    /// <summary>
    /// Simulates a group of identities together instead of one after another, so the group can spread its work over
    /// worker threads and batched physics queries. An identity joins a batch by returning it from
    /// <see cref="PredictedIdentity.simulationBatch"/>. In each simulate pass the manager runs every member's modules
    /// and first-tick start, then calls the batch once, at the position of its first member that simulates in this
    /// pass, and skips the members after that. The batch runs each member's tick itself (from <c>currentInput</c> into
    /// <c>currentState</c>), so no member's result may depend on the order members are processed in.
    /// </summary>
    public interface IPredictionBatch
    {
        void SimulateBatch(ulong tick, float delta, IReadOnlyList<PredictedIdentity> members);
    }

    /// <summary>
    /// While alive, anything spawned is attributed to one identity and lag-compensated queries describe its owner's
    /// screen, as they do while that identity simulates alone.
    /// </summary>
    public readonly struct PredictionSpawnCreatorScope : IDisposable
    {
        private readonly PredictionManager _manager;
        private readonly PredictionManager.SpawnCreatorScope _previous;
        private readonly PredictionManager.LagCompensationViewerScope _previousViewer;

        internal PredictionSpawnCreatorScope(PredictionManager manager, PredictedComponentID creator, PlayerID? viewer)
        {
            _manager = manager;
            _previous = manager ? manager.EnterSpawnCreator(creator) : default;
            _previousViewer = manager ? manager.EnterLagCompensationViewer(viewer) : default;
        }

        public void Dispose()
        {
            if (!_manager)
                return;
            _manager.ExitLagCompensationViewer(_previousViewer);
            _manager.ExitSpawnCreator(_previous);
        }
    }

    public abstract partial class PredictedIdentity
    {
        /// <summary>
        /// The batch this identity is simulated in, or null to simulate alone. Read once per simulate pass.
        /// </summary>
        public virtual IPredictionBatch simulationBatch => null;

        /// <summary>
        /// Attributes spawns to this identity and lag-compensated queries to its owner until disposed, for work a batch
        /// does on this identity's behalf.
        /// </summary>
        public PredictionSpawnCreatorScope EnterSpawnCreatorScope() => new(predictionManager, id, owner);

        internal void RunBatchedPreSimulate(ulong tick, float delta)
        {
            var manager = predictionManager;
            var previousCreator = manager.EnterSpawnCreator(id);
            var previousViewer = manager.EnterLagCompensationViewer(owner);
            try
            {
                SimulateModules(tick, delta);
                BatchedSimulationStart();
            }
            finally
            {
                manager.ExitLagCompensationViewer(previousViewer);
                manager.ExitSpawnCreator(previousCreator);
            }
        }

        internal virtual void BatchedSimulationStart() { }
    }
}
