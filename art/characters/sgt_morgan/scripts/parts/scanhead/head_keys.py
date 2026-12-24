"""The nine expressions of the game head, as sums of the scan model's own shapes. Read by head_scan.py and engine.py."""
# the scan model's own expression shapes carried into the game head as shape keys (ARKit names): what a face needs to
# look alive at game distance. More are one name away (cache/scanhead/ict.npz, expr_names).
FACE_KEYS = {"blink": ("eyeBlink_L", "eyeBlink_R"), "squint": ("eyeSquint_L", "eyeSquint_R"), "brow_down": ("browDown_L", "browDown_R"),
             "brow_up": ("browInnerUp_L", "browInnerUp_R", "browOuterUp_L", "browOuterUp_R"), "jaw_open": ("jawOpen",),
             "smile": ("mouthSmile_L", "mouthSmile_R"), "frown": ("mouthFrown_L", "mouthFrown_R"), "press": ("mouthPress_L", "mouthPress_R"),
             "shout": ("jawOpen", "mouthUpperUp_L", "mouthUpperUp_R", "mouthLowerDown_L", "mouthLowerDown_R", "browDown_L", "browDown_R")}
