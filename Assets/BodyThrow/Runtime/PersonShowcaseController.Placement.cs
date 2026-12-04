using UnityEngine;

namespace EarthOL.BodyThrow
{
    public sealed partial class PersonShowcaseController
    {
        ShowcaseWorldPlacementController m_WorldPlacement;
        ShowcaseWorldPlacementController.Target m_WorldPlacementTarget;

        public void ConfigureWorldPlacement(ShowcaseWorldPlacementController placement) => m_WorldPlacement = placement;

        void ReleaseWorldPlacementTarget()
        {
            m_WorldPlacementTarget?.ReleasePhoto();
            m_WorldPlacementTarget = null;
        }

        void CaptureWorldPlacementTarget(int personId)
        {
            ReleaseWorldPlacementTarget();
            m_WorldPlacementTarget = m_WorldPlacement?.CaptureTarget(personId);
        }

        void LaunchWorldPlacementOnExit()
        {
            var target = m_WorldPlacementTarget;
            m_WorldPlacementTarget = null;
            // Only a successfully generated, retained result has a live target. Opening a collection entry does not.
            if (target == null) return;
            if (m_ModelCreated && m_CurrentEntry != null && m_ModelRoot != null)
                m_WorldPlacement?.TryLaunch(target, m_ModelMesh, m_Photo, m_ModelRoot.transform.localRotation);
            target.ReleasePhoto();
        }
    }
}
