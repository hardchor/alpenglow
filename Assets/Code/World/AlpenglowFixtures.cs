// Runtime helper. Keep the FBX child's imported transforms intact under your vehicle or stall.
using System;
using UnityEngine;

namespace Alpenglow
{
    // Create once per instantiated LOD0–2 interior or stall, before moving either part.
    public sealed class AlpenglowFixtures
    {
        readonly Transform first, second;
        readonly Vector3 restFirst, restSecond;
        readonly Quaternion hinge;
        readonly bool bus;

        public AlpenglowFixtures(Transform model)
        {
            foreach (Transform node in model.GetComponentsInChildren<Transform>(true))
            {
                if (node.name == "SkiBusInterior_Carriage") { first = node; bus = true; }
                if (node.name == "SkiBusInterior_FoldSeat") second = node;
                if (node.name.EndsWith("_LowerShutter", StringComparison.Ordinal)) first = node;
                if (node.name.EndsWith("_UpperShutter", StringComparison.Ordinal)) second = node;
            }
            if (!first || !second || !first.GetComponent<MeshFilter>() || !second.GetComponent<MeshFilter>())
                throw new ArgumentException("Expected a moving interior or market stall at LOD0, 1 or 2.");
            restFirst = first.localPosition;
            restSecond = second.localPosition;
            hinge = second.localRotation;
        }

        // Bus 0 = usable cushion, 1 = clear door. Stall 0 = open, 1 = shut.
        public void Set(float fraction)
        {
            float t = Mathf.Clamp01(fraction);
            // The FBX root converts local +Z into up and local -Y into forward.
            if (bus)
            {
                second.localRotation = hinge * Quaternion.AngleAxis(-90f * Mathf.SmoothStep(0, 1, 2*t), Vector3.right);
                first.localPosition = restFirst + Vector3.up * (.557f * Mathf.SmoothStep(0, 1, 2*t-1));
            }
            else
            {
                var delta = Vector3.forward * (.56f * t);
                first.localPosition = restFirst + delta;
                second.localPosition = restSecond - delta;
            }
        }
    }
}
