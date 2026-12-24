from __future__ import annotations

import math
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage


PROJECT = Path(__file__).resolve().parents[1]
SOURCE = Path(r"C:\Users\17928\DSH生成文件夹\星核消消炮")
SOURCE_V04 = SOURCE / "v04_游戏内触发特效"
OUT = PROJECT / "Assets" / "Resources" / "Art"
PRISM_HERO_SOURCE = PROJECT / "Tools" / "art_sources" / "prism_hero_reference.png"
BOSS_RESKIN_SOURCE = Path(r"C:\Users\17928\DSH生成文件夹")
BOSS_SKILL_SOURCE = PROJECT / "Tools" / "art_sources" / "boss_skills"
OUT.mkdir(parents=True, exist_ok=True)


def find_source(prefix: str, suffix: str) -> Path:
    matches = [p for p in SOURCE.rglob(f"{prefix}*{suffix}") if p.is_file()]
    if not matches:
        raise FileNotFoundError(f"Missing source art: {prefix}*{suffix}")
    return matches[0]


def copy_backgrounds() -> None:
    battle = SOURCE / "v02_10x10版" / "v02_10x10_战斗UI_无字底图.png"
    menu = find_source("04_", ".png")
    shutil.copy2(battle, OUT / "battle_bg.png")
    shutil.copy2(menu, OUT / "menu_bg.png")
    shutil.copy2(find_source("05_", ".png"), OUT / "asset_board_source.png")


def remove_pale_background(crop: Image.Image, fill_holes: bool = False) -> Image.Image:
    rgb = np.asarray(crop.convert("RGB"))
    mx = rgb.max(axis=2)
    mn = rgb.min(axis=2)
    candidate = (mn > 176) & ((mx - mn) < 62)

    labels, count = ndimage.label(candidate, structure=np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]]))
    border_labels = set()
    border_labels.update(np.unique(labels[0, :]).tolist())
    border_labels.update(np.unique(labels[-1, :]).tolist())
    border_labels.update(np.unique(labels[:, 0]).tolist())
    border_labels.update(np.unique(labels[:, -1]).tolist())
    border_labels.discard(0)

    background = np.isin(labels, list(border_labels))
    foreground = ~background
    if fill_holes:
        foreground = ndimage.binary_fill_holes(foreground)
    fg_labels, fg_count = ndimage.label(foreground, structure=np.ones((3, 3), dtype=np.uint8))
    if fg_count > 1:
        areas = ndimage.sum(foreground, fg_labels, index=np.arange(1, fg_count + 1))
        keep = int(np.argmax(areas)) + 1
        foreground = fg_labels == keep
    alpha = np.where(foreground, 255, 0).astype(np.uint8)
    alpha_img = Image.fromarray(alpha, "L").filter(ImageFilter.GaussianBlur(0.55))
    result = crop.convert("RGBA")
    result.putalpha(alpha_img)
    return result


def save_centered_sprite(source: Image.Image, box: tuple[int, int, int, int], name: str,
                         canvas: int = 256, fill_holes: bool = False) -> None:
    left, top, right, bottom = box
    pad = 14
    crop = source.crop((max(0, left - pad), max(0, top - pad), min(source.width, right + pad), min(source.height, bottom + pad)))
    crop = remove_pale_background(crop, fill_holes=fill_holes)
    bbox = crop.getbbox()
    if bbox:
        crop = crop.crop(bbox)
    limit = canvas - 18
    ratio = min(limit / crop.width, limit / crop.height)
    crop = crop.resize((max(1, round(crop.width * ratio)), max(1, round(crop.height * ratio))), Image.Resampling.LANCZOS)
    out = Image.new("RGBA", (canvas, canvas), (0, 0, 0, 0))
    out.alpha_composite(crop, ((canvas - crop.width) // 2, (canvas - crop.height) // 2))
    out.save(OUT / name)


def build_sprites() -> None:
    board_path = OUT / "asset_board_source.png"
    board = Image.open(board_path).convert("RGB")
    sprites = {
        "gem_red.png": (194, 234, 479, 512),
        "gem_blue.png": (644, 194, 919, 479),
        "gem_green.png": (1055, 193, 1331, 479),
        "gem_yellow.png": (1460, 193, 1737, 480),
        "gem_purple.png": (1851, 193, 2129, 479),
        "special_rocket.png": (284, 500, 614, 792),
        "special_bomb.png": (804, 477, 1077, 780),
        "special_prism.png": (1303, 507, 1599, 776),
        "obstacle_bomb.png": (258, 798, 548, 1073),
        "obstacle_ice.png": (774, 815, 1047, 1073),
        "obstacle_vine.png": (1283, 795, 1563, 1077),
        "obstacle_fog.png": (1741, 818, 2132, 1059),
        "cannon.png": (241, 1092, 685, 1330),
        "boss_idle.png": (165, 1361, 630, 1762),
        "boss_angry.png": (713, 1361, 1185, 1763),
        "boss_hurt.png": (1267, 1361, 1738, 1762),
        "boss_defeat.png": (1814, 1362, 2279, 1763),
    }
    solid_cutouts = {
        "special_rocket.png", "special_bomb.png", "special_prism.png", "obstacle_bomb.png",
        "obstacle_ice.png", "cannon.png", "boss_idle.png", "boss_angry.png", "boss_hurt.png", "boss_defeat.png",
    }
    for filename, box in sprites.items():
        save_centered_sprite(board, box, filename, fill_holes=filename in solid_cutouts)
    board_path.unlink(missing_ok=True)


def build_prism_hero_sprite() -> None:
    """Extract the supplied luminous prism as a clean transparent kite silhouette."""
    source = Image.open(PRISM_HERO_SOURCE).convert("RGBA")
    ss = 4
    mask = Image.new("L", (source.width * ss, source.height * ss), 0)
    polygon = [(82, 3), (140, 86), (82, 106), (22, 88)]
    ImageDraw.Draw(mask).polygon([(x * ss, y * ss) for x, y in polygon], fill=255)
    mask = mask.resize(source.size, Image.Resampling.LANCZOS).filter(ImageFilter.GaussianBlur(0.28))
    source.putalpha(mask)
    crop = source.crop((18, 0, 144, 110))
    size = 136
    canvas = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    canvas.alpha_composite(crop, ((size - crop.width) // 2, (size - crop.height) // 2))
    canvas.resize((512, 512), Image.Resampling.LANCZOS).save(OUT / "special_prism.png")


def build_boss_obstacle_sprites() -> None:
    """Prepare the two-stage crate and ice sprites supplied for Boss hazards."""
    source_dir = PROJECT / "Tools" / "art_sources" / "boss_hazards"
    if not source_dir.exists():
        return

    specs = (
        ("crate_full_source.png", "obstacle_crate_full.png", False),
        ("crate_broken_source.png", "obstacle_crate_broken.png", True),
        ("ice_full_source.png", "obstacle_ice_full.png", False),
        ("ice_broken_source.png", "obstacle_ice_broken.png", False),
    )
    for source_name, output_name, open_dark_hole in specs:
        source = Image.open(source_dir / source_name).convert("RGB")
        cutout = remove_pale_background(source)

        if open_dark_hole:
            # The broken crate's black centre is the opening behind the splintered wood.
            # Make only that connected dark component transparent so the covered gem shows through.
            rgba = np.asarray(cutout).copy()
            dark = (rgba[:, :, :3].max(axis=2) < 54) & (rgba[:, :, 3] > 0)
            labels, count = ndimage.label(dark, structure=np.ones((3, 3), dtype=np.uint8))
            center_label = int(labels[rgba.shape[0] // 2, rgba.shape[1] // 2])
            if center_label > 0:
                hole = (labels == center_label).astype(np.uint8) * 255
                hole_alpha = Image.fromarray(hole, "L").filter(ImageFilter.GaussianBlur(0.8))
                cutout.putalpha(Image.fromarray(rgba[:, :, 3], "L"))
                cutout.putalpha(Image.fromarray(
                    np.minimum(np.asarray(cutout.getchannel("A")), 255 - np.asarray(hole_alpha)),
                    "L",
                ))

        bbox = cutout.getbbox()
        if bbox:
            cutout = cutout.crop(bbox)
        canvas = 256
        limit = canvas - 16
        ratio = min(limit / cutout.width, limit / cutout.height)
        cutout = cutout.resize(
            (max(1, round(cutout.width * ratio)), max(1, round(cutout.height * ratio))),
            Image.Resampling.LANCZOS,
        )
        output = Image.new("RGBA", (canvas, canvas), (0, 0, 0, 0))
        output.alpha_composite(cutout, ((canvas - cutout.width) // 2, (canvas - cutout.height) // 2))
        output.save(OUT / output_name)


def remove_connected_pale_background(source: Image.Image) -> Image.Image:
    """Cut out a white-background illustration while keeping detached props and sparkles."""
    rgb = np.asarray(source.convert("RGB"))
    maximum = rgb.max(axis=2)
    minimum = rgb.min(axis=2)
    candidate = (minimum > 202) & ((maximum - minimum) < 54)
    labels, _ = ndimage.label(
        candidate,
        structure=np.array([[0, 1, 0], [1, 1, 1], [0, 1, 0]]),
    )
    border_labels = set()
    border_labels.update(np.unique(labels[0, :]).tolist())
    border_labels.update(np.unique(labels[-1, :]).tolist())
    border_labels.update(np.unique(labels[:, 0]).tolist())
    border_labels.update(np.unique(labels[:, -1]).tolist())
    border_labels.discard(0)
    background = np.isin(labels, list(border_labels))
    foreground = ~background

    # Drop only isolated compression flecks; keep detached wings, gems, shards, and tails.
    fg_labels, component_count = ndimage.label(foreground, structure=np.ones((3, 3), dtype=np.uint8))
    if component_count > 0:
        areas = ndimage.sum(foreground, fg_labels, index=np.arange(1, component_count + 1))
        keep_labels = np.where(areas >= 48)[0] + 1
        foreground = np.isin(fg_labels, keep_labels)

    alpha = np.where(foreground, 255, 0).astype(np.uint8)
    alpha_image = Image.fromarray(alpha, "L").filter(ImageFilter.GaussianBlur(0.42))
    cutout = source.convert("RGBA")
    cutout.putalpha(alpha_image)
    return cutout


def fit_transparent_sprite(source: Image.Image, filename: str, canvas: int, margin: int) -> None:
    source = remove_connected_pale_background(source)
    bbox = source.getbbox()
    if bbox:
        source = source.crop(bbox)
    limit = canvas - margin * 2
    ratio = min(limit / source.width, limit / source.height)
    resized = source.resize(
        (max(1, round(source.width * ratio)), max(1, round(source.height * ratio))),
        Image.Resampling.LANCZOS,
    )
    output = Image.new("RGBA", (canvas, canvas), (0, 0, 0, 0))
    output.alpha_composite(resized, ((canvas - resized.width) // 2, (canvas - resized.height) // 2))
    output.save(OUT / filename)


def build_reskin_assets() -> None:
    """Prepare the six Boss portraits for levels 2-7 and the sixth pink gem."""
    portraits = (
        ("01_红色_火焰魔.png", "boss_fire.png"),
        ("02_蓝色_冰晶海兽.png", "boss_ice.png"),
        ("03_绿色_苔藓精灵.png", "boss_moss.png"),
        ("04_黄橙_雷电兽.png", "boss_thunder.png"),
        ("05_青色_幽灵水母.png", "boss_jellyfish.png"),
        ("06_粉色_糖果妖精.png", "boss_candy.png"),
    )
    for source_name, output_name in portraits:
        source = Image.open(BOSS_RESKIN_SOURCE / source_name).convert("RGB")
        fit_transparent_sprite(source, output_name, 512, 18)

    pink_gem = Image.open(BOSS_RESKIN_SOURCE / "08_粉色_爱心棋子.png").convert("RGB")
    fit_transparent_sprite(pink_gem, "gem_pink.png", 256, 10)


def build_boss_skill_fx_assets() -> None:
    """Prepare flame-column, water-row, and heart-warning skill overlays."""
    specs = (
        ("flame_column.png", "boss_fx_flame_column.png", (512, 1024), False),
        ("water_row.png", "boss_fx_water_row.png", (1024, 512), True),
        ("heart_warning.png", "boss_fx_heart_warning.png", (512, 512), False),
    )
    for source_name, output_name, canvas_size, rotate_for_row in specs:
        source = Image.open(BOSS_SKILL_SOURCE / source_name).convert("RGB")
        cutout = remove_connected_pale_background(source)
        bbox = cutout.getbbox()
        if bbox:
            cutout = cutout.crop(bbox)
        if rotate_for_row:
            cutout = cutout.rotate(90, expand=True)

        canvas_width, canvas_height = canvas_size
        margin = 12
        ratio = min(
            (canvas_width - margin * 2) / cutout.width,
            (canvas_height - margin * 2) / cutout.height,
        )
        resized = cutout.resize(
            (max(1, round(cutout.width * ratio)), max(1, round(cutout.height * ratio))),
            Image.Resampling.LANCZOS,
        )
        output = Image.new("RGBA", canvas_size, (0, 0, 0, 0))
        output.alpha_composite(
            resized,
            ((canvas_width - resized.width) // 2, (canvas_height - resized.height) // 2),
        )
        output.save(OUT / output_name)


def clean_battle_background_for_reskin() -> None:
    """Replace the baked purple Boss and blue cannon crystal with reusable dark recesses."""
    background_path = OUT / "battle_bg.png"
    background = Image.open(background_path).convert("RGBA")

    def paste_circular_patch(center: tuple[int, int], radius: int, painter) -> None:
        supersample = 3
        size = radius * 2
        high_size = size * supersample
        coords = (np.arange(high_size, dtype=np.float32) + 0.5) / supersample - radius
        yy, xx = np.meshgrid(coords, coords, indexing="ij")
        values = painter(xx, yy)
        patch = Image.fromarray(values.astype(np.uint8), "RGBA").resize(
            (size, size),
            Image.Resampling.LANCZOS,
        )
        background.alpha_composite(
            patch,
            (center[0] - radius, center[1] - radius),
        )

    def boss_stage(xx: np.ndarray, yy: np.ndarray) -> np.ndarray:
        distance = np.sqrt(xx * xx + yy * yy)
        rgba = np.zeros((*distance.shape, 4), dtype=np.float32)
        rgba[:, :, 0] = 1
        rgba[:, :, 1] = 7
        rgba[:, :, 2] = 10
        rgba[:, :, 3] = np.where(distance <= 181.5, 255, 0)

        outer_gold = (distance > 176.5) & (distance <= 181.5)
        rgba[outer_gold, :3] = (116, 88, 46)

        rim = (distance > 153.5) & (distance <= 176.5)
        rim_t = np.clip((distance - 153.5) / 23.0, 0.0, 1.0)
        rim_light = np.sin(rim_t * math.pi)
        rgba[rim, 0] = 7 + 11 * rim_light[rim]
        rgba[rim, 1] = 35 + 24 * rim_light[rim]
        rgba[rim, 2] = 40 + 25 * rim_light[rim]

        stage = distance <= 153.5
        radial = np.clip(distance / 153.5, 0.0, 1.0)
        side_light = np.clip(1.0 - np.abs(xx + 28.0) / 170.0, 0.0, 1.0)
        rgba[stage, 0] = 2 + 5 * radial[stage] + 2 * side_light[stage]
        rgba[stage, 1] = 8 + 17 * radial[stage] + 5 * side_light[stage]
        rgba[stage, 2] = 11 + 20 * radial[stage] + 6 * side_light[stage]
        rgba[stage, 3] = 255
        return rgba

    def cannon_recess(xx: np.ndarray, yy: np.ndarray) -> np.ndarray:
        distance = np.sqrt(xx * xx + yy * yy)
        rgba = np.zeros((*distance.shape, 4), dtype=np.float32)
        radial = np.clip(distance / 74.0, 0.0, 1.0)
        rgba[:, :, 0] = 2 - 1 * radial
        rgba[:, :, 1] = 17 - 10 * radial
        rgba[:, :, 2] = 27 - 15 * radial
        rgba[:, :, 3] = np.where(distance <= 74.0, 255, 0)
        inner_bevel = (distance > 69.5) & (distance <= 74.0)
        rgba[inner_bevel, :3] = (5, 56, 68)
        return rgba

    # Coordinates are in the 1472x2624 baked battle background.
    paste_circular_patch((736, 187), 184, boss_stage)
    paste_circular_patch((740, 2340), 74, cannon_recess)
    background.save(background_path)


def build_tower_map_sprites() -> None:
    """Build the mobile tower-map background, vine spine, and semi-circular level nodes."""
    rng = np.random.default_rng(20261222)

    # Purple-blue starfield used behind the scrollable tower.
    width, height = 1080, 1920
    yy, xx = np.mgrid[0:height, 0:width].astype(np.float32)
    nx = xx / width
    ny = yy / height
    base = np.zeros((height, width, 3), dtype=np.float32)
    base[:, :, 0] = 22 + 30 * ny + 22 * np.sin(nx * math.pi)
    base[:, :, 1] = 10 + 24 * (1 - ny) + 10 * np.cos(nx * math.pi)
    base[:, :, 2] = 66 + 62 * (1 - ny) + 28 * np.sin(nx * math.pi)

    glow = np.exp(-(((nx - 0.52) / 0.38) ** 2 + ((ny - 0.40) / 0.30) ** 2))
    base[:, :, 0] += glow * 22
    base[:, :, 1] += glow * 38
    base[:, :, 2] += glow * 80
    mist = np.exp(-(((nx - 0.10) / 0.35) ** 2 + ((ny - 0.72) / 0.22) ** 2))
    base[:, :, 1] += mist * 24
    base[:, :, 2] += mist * 42
    background = Image.fromarray(np.clip(base, 0, 255).astype(np.uint8), "RGB").convert("RGBA")

    stars = Image.new("RGBA", (width, height), (0, 0, 0, 0))
    sd = ImageDraw.Draw(stars)
    for _ in range(160):
        sx = int(rng.integers(18, width - 18))
        sy = int(rng.integers(18, height - 18))
        radius = int(rng.choice([1, 1, 2, 2, 3, 4]))
        alpha = int(rng.integers(65, 180))
        color = (205, 230, 255, alpha) if rng.random() < 0.76 else (255, 228, 132, alpha)
        sd.ellipse((sx - radius, sy - radius, sx + radius, sy + radius), fill=color)
        if radius >= 3:
            sd.line((sx - radius * 3, sy, sx + radius * 3, sy), fill=(190, 225, 255, alpha // 2), width=1)
            sd.line((sx, sy - radius * 3, sx, sy + radius * 3), fill=(190, 225, 255, alpha // 2), width=1)
    background = Image.alpha_composite(background, stars.filter(ImageFilter.GaussianBlur(0.35)))
    background.save(OUT / "tower_bg.png")

    # The same node coordinate formula is used by StarCoreGame.cs:
    # x = 540 + 270*sin((level-1)*0.92), y = 2820-(level-1)*220.
    tower_width, tower_height = 1080, 3200
    node_points = [
        (540.0 + 270.0 * math.sin((level - 1) * 0.92), 2820.0 - (level - 1) * 220.0)
        for level in range(1, 12)
    ]

    def catmull_rom(points: list[tuple[float, float]], steps: int = 22) -> list[tuple[float, float]]:
        sampled: list[tuple[float, float]] = []
        extended = [points[0]] + points + [points[-1]]
        for index in range(1, len(extended) - 2):
            p0, p1, p2, p3 = extended[index - 1:index + 3]
            for step in range(steps):
                t = step / steps
                t2, t3 = t * t, t * t * t
                x = 0.5 * ((2 * p1[0]) + (-p0[0] + p2[0]) * t +
                           (2 * p0[0] - 5 * p1[0] + 4 * p2[0] - p3[0]) * t2 +
                           (-p0[0] + 3 * p1[0] - 3 * p2[0] + p3[0]) * t3)
                y = 0.5 * ((2 * p1[1]) + (-p0[1] + p2[1]) * t +
                           (2 * p0[1] - 5 * p1[1] + 4 * p2[1] - p3[1]) * t2 +
                           (-p0[1] + 3 * p1[1] - 3 * p2[1] + p3[1]) * t3)
                sampled.append((x, y))
        sampled.append(points[-1])
        return sampled

    curve = catmull_rom(node_points)
    scale = 2
    vine = Image.new("RGBA", (tower_width * scale, tower_height * scale), (0, 0, 0, 0))

    def scaled_points(points: list[tuple[float, float]]) -> list[tuple[int, int]]:
        return [(round(x * scale), round(y * scale)) for x, y in points]

    shadow = Image.new("RGBA", vine.size, (0, 0, 0, 0))
    sd = ImageDraw.Draw(shadow)
    sd.line(scaled_points(curve), fill=(2, 10, 18, 185), width=82 * scale, joint="curve")
    shadow = shadow.filter(ImageFilter.GaussianBlur(16 * scale))
    vine = Image.alpha_composite(vine, shadow)

    vd = ImageDraw.Draw(vine)
    vd.line(scaled_points(curve), fill=(12, 54, 30, 255), width=58 * scale, joint="curve")
    vd.line(scaled_points(curve), fill=(48, 128, 42, 255), width=44 * scale, joint="curve")
    vd.line(scaled_points(curve), fill=(113, 197, 62, 255), width=20 * scale, joint="curve")
    highlight_curve = [(x - 7, y - 7) for x, y in curve]
    vd.line(scaled_points(highlight_curve), fill=(205, 245, 126, 180), width=6 * scale, joint="curve")

    leaves = Image.new("RGBA", vine.size, (0, 0, 0, 0))
    ld = ImageDraw.Draw(leaves)
    for index in range(12, len(curve) - 12, 26):
        x, y = curve[index]
        dx = curve[index + 8][0] - curve[index - 8][0]
        dy = curve[index + 8][1] - curve[index - 8][1]
        angle = math.atan2(dy, dx) + (math.pi * 0.56 if (index // 26) % 2 == 0 else -math.pi * 0.56)
        length = 72 if (index // 26) % 5 else 88
        leaf_width = 28 if (index // 26) % 5 else 34
        pts = []
        for theta, radius in [
            (-math.pi / 2, leaf_width), (-math.pi / 4, leaf_width * 0.78),
            (0, length), (math.pi / 4, leaf_width * 0.78), (math.pi / 2, leaf_width)
        ]:
            px = x * scale + math.cos(angle + theta) * radius * scale
            py = y * scale + math.sin(angle + theta) * radius * scale
            pts.append((round(px), round(py)))
        ld.polygon(pts, fill=(48, 122, 42, 248), outline=(17, 66, 30, 255))
        center_angle = angle
        ld.line(
            [(round(x * scale), round(y * scale)),
             (round((x + math.cos(center_angle) * length) * scale),
              round((y + math.sin(center_angle) * length) * scale))],
            fill=(170, 224, 86, 205), width=4 * scale
        )
    leaves = leaves.filter(ImageFilter.GaussianBlur(0.35 * scale))
    vine = Image.alpha_composite(vine, leaves)
    vine = vine.resize((tower_width, tower_height), Image.Resampling.LANCZOS)
    vine.save(OUT / "tower_vine_backdrop.png")

    def make_node(filename: str, dome_top: tuple[int, int, int], dome_bottom: tuple[int, int, int],
                  rim: tuple[int, int, int], shadow_color: tuple[int, int, int]) -> None:
        node_scale = 3
        nw, nh = 340, 230
        node = Image.new("RGBA", (nw * node_scale, nh * node_scale), (0, 0, 0, 0))
        nd = ImageDraw.Draw(node)

        def box(x0: int, y0: int, x1: int, y1: int) -> tuple[int, int, int, int]:
            return (x0 * node_scale, y0 * node_scale, x1 * node_scale, y1 * node_scale)

        shadow_layer = Image.new("RGBA", node.size, (0, 0, 0, 0))
        ImageDraw.Draw(shadow_layer).ellipse(box(32, 126, 308, 218), fill=(0, 5, 13, 160))
        node = Image.alpha_composite(node, shadow_layer.filter(ImageFilter.GaussianBlur(10 * node_scale)))
        nd = ImageDraw.Draw(node)

        nd.ellipse(box(22, 112, 318, 206), fill=(*shadow_color, 255), outline=(4, 29, 45, 255),
                   width=7 * node_scale)
        nd.ellipse(box(27, 105, 313, 187), fill=(*rim, 255), outline=(230, 255, 251, 230),
                   width=5 * node_scale)
        nd.ellipse(box(47, 112, 293, 178), fill=(*dome_bottom, 255), outline=(38, 116, 142, 255),
                   width=5 * node_scale)

        dome_mask = Image.new("L", node.size, 0)
        md = ImageDraw.Draw(dome_mask)
        md.pieslice(box(70, 20, 270, 220), 180, 360, fill=255)
        md.rectangle(box(70, 115, 270, 158), fill=255)
        dome_mask = dome_mask.filter(ImageFilter.GaussianBlur(0.55 * node_scale))

        gradient = Image.new("RGBA", node.size, (0, 0, 0, 0))
        gd = ImageDraw.Draw(gradient)
        for y in range(20 * node_scale, 158 * node_scale):
            t = (y - 20 * node_scale) / (138 * node_scale)
            color = tuple(round(dome_top[c] * (1 - t) + dome_bottom[c] * t) for c in range(3))
            gd.line([(0, y), node.width, y], fill=(*color, 255))
        gradient.putalpha(dome_mask)
        node = Image.alpha_composite(node, gradient)
        nd = ImageDraw.Draw(node)

        nd.arc(box(70, 20, 270, 220), 180, 360, fill=(239, 255, 251, 245), width=8 * node_scale)
        nd.arc(box(91, 42, 249, 199), 205, 322, fill=(220, 255, 255, 155), width=7 * node_scale)
        nd.arc(box(55, 119, 285, 190), 198, 342, fill=(220, 255, 250, 205), width=5 * node_scale)
        nd.ellipse(box(102, 54, 142, 74), fill=(234, 255, 255, 125))
        nd.ellipse(box(158, 45, 184, 59), fill=(234, 255, 255, 85))

        node = node.resize((nw, nh), Image.Resampling.LANCZOS)
        node.save(OUT / filename)

    make_node("tower_node_active.png", (126, 247, 231), (22, 142, 169), (190, 255, 238), (19, 78, 73))
    make_node("tower_node_cleared.png", (255, 231, 114), (29, 155, 153), (255, 242, 176), (91, 80, 30))
    make_node("tower_node_locked.png", (102, 119, 164), (39, 48, 87), (145, 160, 190), (26, 31, 55))


def rounded_gradient(size: tuple[int, int], radius: int, top: tuple[int, int, int, int],
                     bottom: tuple[int, int, int, int], outline=None, outline_width: int = 0,
                     inner_outline=None, inner_inset: int = 0) -> Image.Image:
    ss = 3
    w, h = size
    W, H = w * ss, h * ss
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gradient = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    gd = ImageDraw.Draw(gradient)
    for y in range(H):
        t = y / max(1, H - 1)
        gd.line([(0, y), (W, y)], fill=tuple(round(top[i] * (1 - t) + bottom[i] * t) for i in range(4)))
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, W - 1, H - 1), radius=radius * ss, fill=255)
    im.paste(gradient, (0, 0), mask)
    d = ImageDraw.Draw(im)
    if outline:
        d.rounded_rectangle((outline_width * ss // 2, outline_width * ss // 2, W - 1 - outline_width * ss // 2,
                             H - 1 - outline_width * ss // 2), radius=radius * ss,
                            outline=outline, width=outline_width * ss)
    if inner_outline:
        inset = inner_inset * ss
        d.rounded_rectangle((inset, inset, W - 1 - inset, H - 1 - inset),
                            radius=max(1, radius - inner_inset) * ss, outline=inner_outline, width=2 * ss)
    return im.resize((w, h), Image.Resampling.LANCZOS)


def build_ui_sprites() -> None:
    rounded_gradient((160, 160), 22, (30, 65, 74, 255), (8, 27, 35, 255),
                     outline=(42, 93, 105, 255), outline_width=4,
                     inner_outline=(18, 50, 60, 230), inner_inset=10).save(OUT / "cell_bg.png")

    select = Image.new("RGBA", (160, 160), (0, 0, 0, 0))
    d = ImageDraw.Draw(select)
    d.rounded_rectangle((7, 7, 152, 152), radius=24, outline=(255, 224, 112, 255), width=7)
    d.rounded_rectangle((14, 14, 145, 145), radius=18, outline=(93, 232, 255, 220), width=3)
    select.save(OUT / "cell_select.png")

    rounded_gradient((192, 128), 28, (12, 55, 67, 248), (6, 30, 40, 252),
                     outline=(222, 174, 74, 255), outline_width=5,
                     inner_outline=(48, 108, 116, 210), inner_inset=11).save(OUT / "ui_panel_dark.png")
    rounded_gradient((192, 128), 26, (255, 248, 225, 255), (240, 224, 190, 255),
                     outline=(217, 165, 69, 255), outline_width=5,
                     inner_outline=(255, 255, 255, 210), inner_inset=10).save(OUT / "ui_cream.png")
    rounded_gradient((256, 64), 27, (158, 93, 232, 255), (86, 42, 155, 255),
                     outline=(246, 210, 111, 255), outline_width=5).save(OUT / "ui_purple_bar.png")
    rounded_gradient((256, 112), 42, (130, 238, 77, 255), (37, 157, 35, 255),
                     outline=(255, 207, 82, 255), outline_width=7,
                     inner_outline=(231, 255, 164, 180), inner_inset=11).save(OUT / "ui_button_green.png")
    rounded_gradient((256, 96), 32, (35, 105, 118, 255), (10, 52, 66, 255),
                     outline=(238, 191, 82, 255), outline_width=6,
                     inner_outline=(93, 220, 233, 180), inner_inset=10).save(OUT / "ui_button_dark.png")
    rounded_gradient((256, 60), 28, (91, 235, 255, 255), (18, 145, 205, 255),
                     outline=(224, 254, 255, 220), outline_width=3).save(OUT / "energy_fill.png")

    badge = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    d = ImageDraw.Draw(badge)
    d.ellipse((7, 7, 120, 120), fill=(196, 42, 31, 255), outline=(255, 218, 115, 255), width=7)
    d.ellipse((18, 15, 110, 104), fill=(231, 65, 44, 255))
    badge.save(OUT / "ui_badge_red.png")

    ring = Image.new("RGBA", (192, 192), (0, 0, 0, 0))
    d = ImageDraw.Draw(ring)
    d.ellipse((8, 8, 183, 183), outline=(255, 212, 88, 255), width=10)
    d.ellipse((20, 20, 171, 171), outline=(255, 250, 204, 220), width=4)
    ring.save(OUT / "ui_ring_gold.png")

    slot = Image.new("RGBA", (320, 240), (0, 0, 0, 0))
    d = ImageDraw.Draw(slot)
    d.rounded_rectangle((10, 10, 309, 229), radius=34, fill=(255, 224, 104, 32),
                        outline=(255, 226, 112, 255), width=10)
    d.rounded_rectangle((25, 25, 294, 214), radius=24, outline=(85, 235, 255, 235), width=5)
    slot.save(OUT / "slot_select.png")

    for name, rgb in (
        ("glow_cyan.png", (64, 226, 255)),
        ("glow_red.png", (255, 74, 58)),
        ("vfx_glow_warm.png", (255, 184, 92)),
        ("vfx_glow_prism.png", (178, 154, 255)),
    ):
        arr = np.zeros((256, 256, 4), dtype=np.uint8)
        yy, xx = np.ogrid[:256, :256]
        dist = np.sqrt((xx - 127.5) ** 2 + (yy - 127.5) ** 2) / 127.5
        alpha = np.clip(np.maximum(1.0 - dist, 0.0) ** 2.2 * 255, 0, 255).astype(np.uint8)
        arr[:, :, 0], arr[:, :, 1], arr[:, :, 2], arr[:, :, 3] = rgb[0], rgb[1], rgb[2], alpha
        Image.fromarray(arr, "RGBA").save(OUT / name)

    fog = Image.new("RGBA", (200, 200), (0, 0, 0, 0))
    fd = ImageDraw.Draw(fog)
    for cx, cy, rx, ry, col in [
        (60, 70, 58, 52, (30, 18, 50, 222)), (126, 64, 62, 56, (35, 19, 56, 226)),
        (96, 112, 78, 62, (23, 15, 42, 236)), (57, 133, 52, 48, (29, 17, 47, 224)),
        (143, 132, 53, 50, (26, 16, 43, 228)), (100, 84, 48, 42, (70, 39, 105, 175)),
    ]:
        fd.ellipse((cx - rx, cy - ry, cx + rx, cy + ry), fill=col)
    fog = fog.filter(ImageFilter.GaussianBlur(8))
    fog.save(OUT / "fog_cell.png")

    bullet = Image.new("RGBA", (128, 128), (0, 0, 0, 0))
    bd = ImageDraw.Draw(bullet)
    for radius, alpha in ((54, 55), (42, 110), (30, 220)):
        bd.ellipse((64 - radius, 64 - radius, 64 + radius, 64 + radius), fill=(70, 230, 255, alpha))
    bd.ellipse((42, 42, 86, 86), fill=(238, 255, 255, 255))
    bullet = bullet.filter(ImageFilter.GaussianBlur(2.5))
    bullet.save(OUT / "bullet.png")

    spark = Image.new("RGBA", (96, 96), (0, 0, 0, 0))
    sd = ImageDraw.Draw(spark)
    pts = []
    for i in range(16):
        r = 42 if i % 2 == 0 else 13
        a = -math.pi / 2 + i * math.pi / 8
        pts.append((48 + r * math.cos(a), 48 + r * math.sin(a)))
    sd.polygon(pts, fill=(255, 238, 128, 255))
    sd.ellipse((36, 36, 60, 60), fill=(255, 255, 235, 255))
    spark = spark.filter(ImageFilter.GaussianBlur(0.8))
    spark.save(OUT / "spark.png")


def build_vfx_assets() -> None:
    beam = Image.open(SOURCE_V04 / "v04_VFX层_火箭光束.png").convert("RGB")
    beam = beam.crop((0, 560, 2624, 860)).resize((1360, 155), Image.Resampling.LANCZOS)
    beam.save(OUT / "vfx_rocket_beam.png")

    blast = Image.open(SOURCE_V04 / "v04_VFX层_炸弹爆炸.png").convert("RGB")
    blast.resize((1024, 1024), Image.Resampling.LANCZOS).save(OUT / "vfx_bomb_blast.png")

    rays = Image.open(SOURCE_V04 / "v04_VFX层_棱镜彩虹.png").convert("RGB")
    rays.resize((1024, 1024), Image.Resampling.LANCZOS).save(OUT / "vfx_prism_rays.png")


def build_toolbar_overlays() -> None:
    battle = Image.open(OUT / "battle_bg.png").convert("RGBA")

    def save_pair(name: str, box: tuple[int, int, int, int],
                  outer: tuple[int, int, int, int], badge_centers: list[tuple[int, int]]) -> None:
        crop = battle.crop(box).copy()
        w, h = crop.size
        ss = 3
        mask = Image.new("L", (w * ss, h * ss), 0)
        draw = ImageDraw.Draw(mask)
        x0, y0, x1, y1 = outer
        draw.rounded_rectangle((x0 * ss, y0 * ss, x1 * ss, y1 * ss), radius=36 * ss, fill=255)
        for cx, cy in badge_centers:
            radius = 39
            draw.ellipse(((cx - radius) * ss, (cy - radius) * ss,
                          (cx + radius) * ss, (cy + radius) * ss), fill=255)
        mask = mask.resize((w, h), Image.Resampling.LANCZOS).filter(ImageFilter.GaussianBlur(0.55))
        crop.putalpha(mask)
        crop.save(OUT / name)

    # Enlarged overlay cards cover the baked cards and blank badges in the no-text background.
    save_pair(
        "tool_pair_left.png",
        (40, 2192, 540, 2495),
        (12, 16, 489, 291),
        [(215, 49), (435, 49)],
    )
    save_pair(
        "tool_pair_right.png",
        (962, 2192, 1468, 2495),
        (16, 16, 492, 291),
        [(203, 49), (453, 49)],
    )


def main() -> None:
    copy_backgrounds()
    build_sprites()
    build_prism_hero_sprite()
    build_boss_obstacle_sprites()
    build_tower_map_sprites()
    build_ui_sprites()
    build_vfx_assets()
    build_toolbar_overlays()
    build_reskin_assets()
    build_boss_skill_fx_assets()
    clean_battle_background_for_reskin()
    print(f"Prepared {len(list(OUT.glob('*.png')))} PNG assets in {OUT}")


if __name__ == "__main__":
    main()
