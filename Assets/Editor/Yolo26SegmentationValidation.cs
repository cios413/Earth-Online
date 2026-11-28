using Unity.Sentis;
using UnityEditor;
using UnityEngine;

namespace EarthOL.EditorTools
{
    public static class Yolo26SegmentationValidation
    {
        [MenuItem("EarthOL/Validation/YOLO26 Segmentation Model")]
        public static void ValidateModel()
        {
            var asset = Resources.Load<ModelAsset>("Models/yolo26n-person-seg");
            if (asset == null) throw new System.InvalidOperationException("YOLO26n-Seg ModelAsset did not import.");

            var model = ModelLoader.Load(asset);
            using (var worker = new Worker(model, BackendType.CPU))
            using (var input = new Tensor<float>(new TensorShape(1, 3, 416, 416)))
            {
                worker.Schedule(input);
                ValidateShape(worker.PeekOutput("boxes_raw") as Tensor<float>, 4, 3549);
                ValidateShape(worker.PeekOutput("scores_raw") as Tensor<float>, 80, 3549);
                ValidateShape(worker.PeekOutput("mask_coefficients") as Tensor<float>, 32, 3549);
                var prototypes = worker.PeekOutput("prototypes") as Tensor<float>;
                if (prototypes == null || prototypes.shape.rank != 4 || prototypes.shape[0] != 1 ||
                    prototypes.shape[1] != 32 || prototypes.shape[2] != 104 || prototypes.shape[3] != 104)
                    throw new System.InvalidOperationException("Unexpected YOLO26 prototypes output: " + prototypes?.shape);
                prototypes.CompleteAllPendingOperations();
                var values = prototypes.AsReadOnlyNativeArray();
                for (int i = 0; i < values.Length; i++)
                    if (float.IsNaN(values[i]) || float.IsInfinity(values[i]))
                        throw new System.InvalidOperationException("YOLO26 prototypes contain a non-finite value.");
            }
            Debug.Log("[Yolo26SegValidation] PASS: Sentis imported and ran YOLO26n-Seg with expected box, score, coefficient and prototype tensors.");
        }

        static void ValidateShape(Tensor<float> tensor, int channels, int anchors)
        {
            if (tensor == null || tensor.shape.rank != 3 || tensor.shape[0] != 1 ||
                tensor.shape[1] != channels || tensor.shape[2] != anchors)
                throw new System.InvalidOperationException("Unexpected YOLO26 output. Expected [1," + channels + "," + anchors + "] but got " + tensor?.shape);
        }
    }
}
