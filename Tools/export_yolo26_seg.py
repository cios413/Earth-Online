"""Export the official YOLO26n-Seg one-to-many head for Unity Sentis.

Checkpoint: https://github.com/ultralytics/assets/releases/download/v8.4.0/yolo26n-seg.pt
The checkpoint is distributed by Ultralytics under AGPL-3.0.
"""

import argparse
from pathlib import Path

import torch
from ultralytics import YOLO
from ultralytics.nn.modules import C2f


class RawSegmentation(torch.nn.Module):
    def __init__(self, model):
        super().__init__()
        self.layers = model.model
        self.saved_layers = set(model.save)
        self.head = self.layers[-1]

    def forward(self, image):
        saved = []
        value = image
        for layer in self.layers[:-1]:
            if layer.f != -1:
                value = (
                    saved[layer.f]
                    if isinstance(layer.f, int)
                    else [value if index == -1 else saved[index] for index in layer.f]
                )
            value = layer.forward_split(value) if isinstance(layer, C2f) else layer(value)
            saved.append(value if layer.i in self.saved_layers else None)

        features = [saved[index] for index in self.head.f]
        predictions = self.head.forward_head(features, **self.head.one2many)
        prototypes = self.head.proto(features)
        return predictions["boxes"], predictions["scores"], predictions["mask_coefficient"], prototypes


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("weights", type=Path)
    parser.add_argument(
        "--output",
        type=Path,
        default=Path(__file__).resolve().parents[1] / "Assets/Resources/Models/yolo26n-person-seg.onnx",
    )
    args = parser.parse_args()
    torch.set_num_threads(2)
    model = YOLO(args.weights).model.float().eval()
    head = model.model[-1]
    if not head.end2end or head.reg_max != 1 or head.nc != 80 or head.nm != 32:
        raise ValueError("Expected the official YOLO26n-Seg COCO checkpoint with 32 mask coefficients")
    if model.names.get(0) != "person":
        raise ValueError("Expected COCO class 0 to be person")

    args.output.parent.mkdir(parents=True, exist_ok=True)
    with torch.inference_mode():
        torch.onnx.export(
            RawSegmentation(model).eval(),
            torch.zeros(1, 3, 416, 416),
            args.output,
            input_names=["image"],
            output_names=["boxes_raw", "scores_raw", "mask_coefficients", "prototypes"],
            opset_version=12,
            dynamo=False,
            external_data=False,
        )


if __name__ == "__main__":
    main()
