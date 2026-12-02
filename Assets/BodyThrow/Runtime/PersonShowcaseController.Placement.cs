using UnityEngine;

namespace EarthOL.BodyThrow
{
    public sealed partial class PersonShowcaseController
    {
        ShowcaseWorldPlacementController m_WorldPlacement;
        ShowcaseWorldPlacementController.Target m_WorldPlacementTarget;

        public void ConfigureWorldPlacement(ShowcaseWorldPlacementController placement) => m_WorldPlacement = placement;

        void CaptureWorldPlacementTarget(int personId) => m_WorldPlacementTarget = m_WorldPlacement?.CaptureTarget(personId);

        void LaunchWorldPlacementOnExit()
        {
            var target = m_WorldPlacementTarget;
            m_WorldPlacementTarget = null;
            // Only a successfully generated, retained result has a live target. Opening a collection entry does not.
            if (!m_ModelCreated || m_CurrentEntry == null || target == null || m_ModelRoot == null) return;
            m_WorldPlacement?.TryLaunch(target, m_ModelMesh, m_Photo, m_ModelRoot.transform.localRotation);
        }
    }
}
