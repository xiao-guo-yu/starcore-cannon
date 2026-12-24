from __future__ import annotations

import math
from pathlib import Path
from typing import Iterable

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont


PROJECT = Path(__file__).resolve().parents[1]
ART = PROJECT / "Assets" / "Resources" / "Art"
OUT = PROJECT / "docs" / "design" / "levels"
OUT.mkdir(parents=True, exist_ok=True)

FONT_REGULAR = Path(r"C:\Windows\Fonts\NotoSansSC-VF.ttf")
FONT_BOLD = Path(r"C:\Windows\Fonts\msyhbd.ttc")


def font(size: int, bold: bool = False) -> ImageFont.FreeTypeFont:
    path = FONT_BOLD if bold and FONT_BOLD.exists() else FONT_REGULAR
    return ImageFont.truetype(str(path), size=size)


def asset(name: str, size: tuple[int, int]) -> Image.Image:
    return Image.open(ART / name).convert("RGBA").resize(size, Image.Resampling.LANCZOS)


TILE_BG = asset("cell_bg.png", (72, 72))
GEMS = {
    0: asset("gem_red.png", (58, 58)),
    1: asset("gem_blue.png", (58, 58)),
    2: asset("gem_green.png", (58, 58)),
    3: asset("gem_yellow.png", (58, 58)),
    4: asset("gem_purple.png", (58, 58)),
}
HAZARDS = {
    "vine": asset("obstacle_vine.png", (66, 66)),
    "crate": asset("obstacle_crate_full.png", (68, 68)),
    "fog": asset("fog_cell.png", (70, 70)),
    "ice": asset("obstacle_ice_full.png", (68, 68)),
}
SPECIALS = {
    "plane": asset("special_rocket.png", (62, 62)),
    "bomb": asset("special_bomb.png", (62, 62)),
    "prism": asset("special_prism.png", (64, 64)),
}


def rect_cells(rows: Iterable[int], cols: Iterable[int]) -> list[tuple[int, int]]:
    return [(r, c) for r in rows for c in cols]


def region_cells(anchor_row: int, anchor_col: int) -> list[tuple[int, int]]:
    return [(anchor_row + dr, anchor_col + dc) for dr in range(2) for dc in range(2)]


LEVELS = [
    {
        "level": 1,
        "title": "星核初醒",
        "phase": "引导爽快",
        "difficulty": 1.0,
        "time": 110,
        "boss": 420,
        "energy": 40,
        "tools": "标准配置",
        "goals": ["主目标：击败阿霸", "次目标：触发 3 次飞机或炸弹"],
        "new_elements": ["基础消除", "满能开炮", "飞机 / 炸弹 / 棱镜"],
        "boss_skills": "低频木箱与黑雾；不加入调换、藤蔓和冰封。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 7,000", "★★★ 炮台耐久 ≥ 80%"],
        "intent": "开放棋盘、先给爽快感。用三个特殊块示例教会玩家“换位触发”，完全不设置预置障碍。",
        "vines": [],
        "crates": [],
        "fog": [],
        "ice": [],
        "swap_regions": False,
        "specials": {(4, 4): "plane", (4, 5): "bomb", (4, 6): "prism"},
    },
    {
        "level": 2,
        "title": "木箱工坊",
        "phase": "元素教学",
        "difficulty": 1.4,
        "time": 105,
        "boss": 420,
        "energy": 30,
        "tools": "标准配置",
        "goals": ["主目标：清除全部 8 个木箱", "次目标：击败阿霸"],
        "new_elements": ["木箱：完好 → 破损 → 消失"],
        "boss_skills": "木箱投放；其他技能待解锁。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 8,500", "★★★ 木箱全部清除"],
        "intent": "只引入一种两层耐久障碍。木箱分成两组，让玩家在首波规划邻格消除，而不是盲目追分。",
        "vines": [],
        "crates": [(2, 2), (2, 3), (2, 4), (6, 2), (6, 3), (7, 6), (7, 7), (8, 7)],
        "fog": [],
        "ice": [],
        "swap_regions": False,
        "specials": {(5, 5): "plane"},
    },
    {
        "level": 3,
        "title": "雾中航线",
        "phase": "信息遮蔽",
        "difficulty": 1.9,
        "time": 100,
        "boss": 420,
        "energy": 25,
        "tools": "标准配置",
        "goals": ["主目标：驱散全部 8 格黑雾", "次目标：清除 4 个木箱"],
        "new_elements": ["黑雾：遮挡棋子、邻格消除驱散"],
        "boss_skills": "黑雾、木箱。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 9,000", "★★★ 60 秒内驱散全部黑雾"],
        "intent": "雾块分居两处，迫使玩家读取局部颜色并靠近清除。棋盘中央保留宽阔通道，避免信息遮蔽变成纯随机。",
        "vines": [],
        "crates": [(2, 1), (3, 1), (6, 7), (7, 7)],
        "fog": [(2, 4), (2, 5), (3, 4), (3, 5), (6, 1), (6, 2), (7, 1), (7, 2)],
        "ice": [],
        "swap_regions": False,
        "specials": {(4, 5): "bomb"},
    },
    {
        "level": 4,
        "title": "冰封回廊",
        "phase": "两层节奏",
        "difficulty": 2.2,
        "time": 95,
        "boss": 420,
        "energy": 20,
        "tools": "标准配置",
        "goals": ["主目标：击碎全部 8 格冰块", "次目标：守住炮台耐久"],
        "new_elements": ["冰块：完好 → 裂纹 → 消失"],
        "boss_skills": "冰封、少量木箱。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 9,500", "★★★ 55 秒内清除全部冰块"],
        "intent": "用两个 2×2 冰区建立“两轮触碰”的节奏。左右对角分布，鼓励使用横向飞机打通两侧。",
        "vines": [],
        "crates": [(1, 7), (2, 7), (7, 2), (8, 2)],
        "fog": [],
        "ice": [(1, 1), (1, 2), (2, 1), (2, 2), (7, 7), (7, 8), (8, 7), (8, 8)],
        "swap_regions": False,
        "specials": {(4, 4): "prism", (5, 5): "plane"},
    },
    {
        "level": 5,
        "title": "藤蔓哨塔",
        "phase": "中段 Boss",
        "difficulty": 3.0,
        "time": 90,
        "boss": 540,
        "energy": 20,
        "tools": "标准配置",
        "goals": ["主目标：击败 540 血阿霸", "次目标：斩断全部 9 格藤蔓"],
        "new_elements": ["3×3 藤蔓区域", "藤蔓 + 冰封组合"],
        "boss_skills": "藤蔓、木箱、冰封。",
        "stars": ["★ 击败阿霸", "★★ 首波清除 9 格藤蔓", "★★★ 积分 ≥ 12,000"],
        "intent": "首个难度峰。中央藤蔓切断棋盘，四角冰块要求绕路处理；仍保留足够开放格，让玩家看到明确推进路线。",
        "vines": rect_cells(range(2, 5), range(4, 7)),
        "crates": [],
        "fog": [],
        "ice": [(7, 1), (7, 2), (8, 1), (8, 2)],
        "swap_regions": False,
        "specials": {(5, 1): "bomb", (5, 8): "plane"},
    },
    {
        "level": 6,
        "title": "换位谜题",
        "phase": "回落变奏",
        "difficulty": 2.3,
        "time": 95,
        "boss": 420,
        "energy": 35,
        "tools": "标准配置",
        "goals": ["主目标：在换位干扰下驱散 6 格黑雾", "次目标：合成一次棱镜"],
        "new_elements": ["四角 2×2 区域随机调换"],
        "boss_skills": "区域调换、黑雾。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 10,000", "★★★ 调换后 2 步内完成连锁"],
        "intent": "难度在 5 关后主动回落，但玩法转为轻 puzzle。调换会把远离目标的棋子送到四角，鼓励利用“反转”而非单纯堆数值。",
        "vines": [],
        "crates": [(1, 1), (1, 2), (2, 1), (7, 8), (8, 7), (8, 8)],
        "fog": [(4, 4), (4, 5), (4, 6), (5, 4), (5, 5), (5, 6)],
        "ice": [],
        "swap_regions": True,
        "specials": {(3, 3): "prism", (6, 6): "bomb"},
    },
    {
        "level": 7,
        "title": "冰火双线",
        "phase": "分线进阶",
        "difficulty": 3.0,
        "time": 90,
        "boss": 540,
        "energy": 20,
        "tools": "标准配置",
        "goals": ["主目标：清除 8 木箱 + 8 冰块", "次目标：击败阿霸"],
        "new_elements": ["左右双线障碍管理", "飞机跨区清除"],
        "boss_skills": "木箱、冰封、区域调换。",
        "stars": ["★ 击败阿霸", "★★ 清除至少 12 层障碍", "★★★ 积分 ≥ 13,000"],
        "intent": "左半木箱、右半冰块，让玩家在两条进度线之间切换。区域调换只扰动四角，不破坏主要破障路线。",
        "vines": [],
        "crates": [(1, 1), (2, 1), (3, 1), (4, 1), (1, 4), (2, 4), (7, 1), (8, 1)],
        "fog": [],
        "ice": [(1, 6), (1, 7), (2, 6), (2, 7), (6, 7), (6, 8), (7, 7), (7, 8)],
        "swap_regions": True,
        "specials": {(4, 5): "plane", (5, 5): "bomb"},
    },
    {
        "level": 8,
        "title": "藤雾迷宫",
        "phase": "路径规划",
        "difficulty": 3.7,
        "time": 88,
        "boss": 540,
        "energy": 20,
        "tools": "标准配置",
        "goals": ["主目标：清除 9 藤蔓 + 6 黑雾", "次目标：击碎 4 格冰块"],
        "new_elements": ["藤蔓 + 黑雾复合封锁", "先开路再破冰"],
        "boss_skills": "藤蔓、黑雾、冰封。",
        "stars": ["★ 击败阿霸", "★★ 清除全部藤蔓和黑雾", "★★★ 炮台耐久 ≥ 70%"],
        "intent": "菱形三段结构：右上藤蔓、中央黑雾、左下冰块。先打开藤蔓，再利用中部雾区连通左右，属于明确的三阶段推进。",
        "vines": rect_cells(range(2, 5), range(6, 9)),
        "crates": [],
        "fog": rect_cells(range(5, 7), range(2, 5)),
        "ice": [(7, 1), (7, 2), (8, 1), (8, 2)],
        "swap_regions": False,
        "specials": {(6, 7): "prism", (1, 4): "bomb"},
    },
    {
        "level": 9,
        "title": "三重封锁",
        "phase": "资源高压",
        "difficulty": 4.4,
        "time": 96,
        "boss": 630,
        "energy": 45,
        "tools": "每项额外 +1",
        "goals": ["主目标：击败 630 血狂暴阿霸", "次目标：清除 20 层障碍"],
        "new_elements": ["木箱 + 冰封 + 黑雾", "双向调换干扰"],
        "boss_skills": "木箱、冰封、黑雾、区域调换。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 15,000", "★★★ 炮台耐久 ≥ 60%"],
        "intent": "第二难度峰。障碍总量高，但用 45 初始能量和额外道具做补偿；目标是把压力放在路线选择，而不是让玩家无牌可打。",
        "vines": [],
        "crates": [(1, 1), (2, 2), (3, 3), (4, 4), (5, 5), (6, 6), (7, 7), (8, 8)],
        "fog": [(5, 1), (5, 2), (5, 3), (6, 1), (6, 2), (6, 3)],
        "ice": region_cells(1, 7) + region_cells(7, 1),
        "swap_regions": True,
        "specials": {(4, 2): "prism", (4, 7): "bomb", (8, 5): "plane"},
    },
    {
        "level": 10,
        "title": "云端决斗",
        "phase": "终章",
        "difficulty": 5.0,
        "time": 90,
        "boss": 630,
        "energy": 30,
        "tools": "标准配置",
        "goals": ["主目标：击败 630 血阿霸", "次目标：炮台耐久 ≥ 50%"],
        "new_elements": ["五类阻碍完整轮换", "终章综合考试"],
        "boss_skills": "藤蔓、木箱、黑雾、调换、冰封全部启用。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 18,000", "★★★ 炮台耐久 ≥ 70%"],
        "intent": "终章不靠无限加血，而是要求识别 Boss 五技能节奏：先破藤蔓、再处理木箱、用区域调换寻找飞机与棱镜组合，最后在狂暴阶段守炮台。",
        "vines": rect_cells(range(1, 4), range(1, 4)),
        "crates": [(1, 6), (2, 7), (3, 8), (6, 1), (7, 2), (8, 3), (7, 8)],
        "fog": rect_cells(range(6, 8), range(4, 7)),
        "ice": [(8, 7), (8, 8), (9, 7), (9, 8)],
        "swap_regions": True,
        "specials": {(4, 4): "prism", (4, 5): "bomb", (5, 5): "plane"},
    },
    {
        "level": 11,
        "title": "阿霸试炼",
        "phase": "原测试 Boss",
        "difficulty": 4.6,
        "time": 90,
        "boss": 540,
        "energy": 0,
        "tools": "3 / 3 / 2 / 1",
        "goals": ["主目标：按原测试配置击败阿霸", "次目标：炮台耐久 ≥ 50%"],
        "new_elements": ["保留已测试 Boss 配置", "五类阻碍完整轮换"],
        "boss_skills": "3×3 藤蔓、10 木箱、6 黑雾、四角 2×2 调换、单次 2×2 冰封；每 6 秒轮换，30% 血进入狂暴。",
        "stars": ["★ 击败阿霸", "★★ 积分 ≥ 12,000", "★★★ 炮台耐久 ≥ 70%"],
        "intent": "完整保留此前已经验证的 Boss 测试关：90 秒、540 血、100 能量开炮、单炮 30 伤害、标准道具、开局无障碍。放在原创 10 关之后作为回归验收与自由测试终章。",
        "vines": [],
        "crates": [],
        "fog": [],
        "ice": [],
        "swap_regions": True,
        "specials": {},
    },
]


def gradient_background(size: tuple[int, int]) -> Image.Image:
    w, h = size
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    t = yy / max(1, h - 1)
    rgb = np.zeros((h, w, 4), dtype=np.float32)
    rgb[:, :, 0] = 15 * (1 - t) + 47 * t
    rgb[:, :, 1] = 14 * (1 - t) + 20 * t
    rgb[:, :, 2] = 55 * (1 - t) + 86 * t
    glow = np.maximum(
        0.0,
        1.0 - np.hypot((xx - w * 0.52) / w, (yy - h * 0.34) / h) * 1.65,
    )
    rgb[:, :, 0] += glow * 24
    rgb[:, :, 1] += glow * 28
    rgb[:, :, 2] += glow * 75
    rgb[:, :, 3] = 255
    return Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8), "RGBA")


def wrap_text(draw: ImageDraw.ImageDraw, text: str, text_font: ImageFont.FreeTypeFont,
              max_width: int) -> list[str]:
    lines: list[str] = []
    current = ""
    for ch in text:
        if ch == "\n":
            lines.append(current)
            current = ""
            continue
        trial = current + ch
        if draw.textlength(trial, font=text_font) > max_width and current:
            lines.append(current)
            current = ch
        else:
            current = trial
    if current:
        lines.append(current)
    return lines


def draw_wrapped(draw: ImageDraw.ImageDraw, xy: tuple[int, int], text: str,
                 text_font: ImageFont.FreeTypeFont, fill: tuple[int, int, int, int],
                 max_width: int, line_height: int) -> int:
    x, y = xy
    for line in wrap_text(draw, text, text_font, max_width):
        draw.text((x, y), line, font=text_font, fill=fill)
        y += line_height
    return y


def draw_board(card: Image.Image, level: dict) -> None:
    draw = ImageDraw.Draw(card, "RGBA")
    board_x, board_y, cell = 65, 250, 76
    board_size = cell * 10
    draw.rounded_rectangle((board_x - 22, board_y - 22, board_x + board_size + 22, board_y + board_size + 22),
                           radius=34, fill=(4, 25, 36, 242), outline=(255, 208, 92, 235), width=5)

    vines = set(level["vines"])
    crates = set(level["crates"])
    fog = set(level["fog"])
    ice = set(level["ice"])
    specials = level.get("specials", {})

    for r in range(10):
        for c in range(10):
            x = board_x + c * cell + 2
            y = board_y + r * cell + 2
            card.alpha_composite(TILE_BG, (x, y))
            color = (r * 2 + c) % 5
            card.alpha_composite(GEMS[color], (x + 7, y + 7))
            if (r, c) in fog:
                card.alpha_composite(HAZARDS["fog"], (x + 3, y + 3))
            elif (r, c) in ice:
                card.alpha_composite(HAZARDS["ice"], (x + 4, y + 4))
            elif (r, c) in crates:
                card.alpha_composite(HAZARDS["crate"], (x + 4, y + 4))
            elif (r, c) in vines:
                card.alpha_composite(HAZARDS["vine"], (x + 5, y + 5))
            elif (r, c) in specials:
                card.alpha_composite(SPECIALS[specials[(r, c)]], (x + 7, y + 7))

    if level["swap_regions"]:
        anchors = [(0, 2), (0, 7), (8, 2), (8, 7)]
        for ar, ac in anchors:
            x0 = board_x + ac * cell + 2
            y0 = board_y + ar * cell + 2
            x1 = x0 + cell * 2 - 4
            y1 = y0 + cell * 2 - 4
            draw.rounded_rectangle((x0, y0, x1, y1), radius=14, outline=(255, 116, 56, 235), width=5)
            draw.ellipse((x0 + 2, y0 + 2, x0 + 38, y0 + 38), fill=(255, 116, 56, 230))
            draw.text((x0 + 11, y0 + 2), "⇄", font=font(22, True), fill=(255, 250, 230, 255))

    legend_y = board_y + board_size + 42
    draw.text((board_x, legend_y), "棋盘预置", font=font(29, True), fill=(255, 214, 112, 255))
    legend = [
        ("vine", "藤蔓"),
        ("crate", "木箱"),
        ("fog", "黑雾"),
        ("ice", "冰块"),
    ]
    lx = board_x
    ly = legend_y + 52
    for key, label in legend:
        card.alpha_composite(HAZARDS[key].resize((48, 48), Image.Resampling.LANCZOS), (lx, ly))
        draw.text((lx + 54, ly + 8), label, font=font(22), fill=(236, 241, 255, 235))
        lx += 170

    draw.rounded_rectangle((board_x, legend_y + 120, board_x + board_size, legend_y + 238),
                           radius=22, fill=(92, 34, 106, 158), outline=(238, 132, 80, 190), width=3)
    if level["swap_regions"]:
        draw.text((board_x + 22, legend_y + 136), "橙框 = 四角 2×2 调换区", font=font(24, True),
                  fill=(255, 166, 105, 255))
        draw.text((board_x + 22, legend_y + 178), "调换只移动棋子，不产生可击破实体", font=font(21),
                  fill=(255, 235, 220, 225))
    else:
        draw.text((board_x + 22, legend_y + 136), "开局可操作区超过 70%", font=font(24, True),
                  fill=(255, 235, 220, 255))
        draw.text((board_x + 22, legend_y + 178), "避免开局锁死与无意义等待", font=font(21),
                  fill=(255, 235, 220, 225))


def draw_card(level: dict) -> Image.Image:
    width, height = 1440, 1640
    card = gradient_background((width, height))
    draw = ImageDraw.Draw(card, "RGBA")

    # Header
    draw.rectangle((0, 0, width, 202), fill=(5, 16, 43, 205))
    draw.ellipse((48, 42, 176, 170), fill=(255, 202, 74, 255), outline=(255, 248, 200, 255), width=5)
    draw.text((69, 62), f"{level['level']:02d}", font=font(56, True), fill=(45, 29, 38, 255))
    draw.text((205, 36), level["title"], font=font(58, True), fill=(255, 226, 133, 255))
    draw.text((208, 118), "云端藤塔 · 原创关卡提案", font=font(25), fill=(190, 222, 255, 230))

    # Badges
    badges = [
        (f"限时 {level['time']}s", (26, 126, 167, 235)),
        (f"BOSS {level['boss']}", (124, 57, 159, 235)),
        (f"难度 {level['difficulty']:.1f}", (185, 83, 39, 235)),
    ]
    bx = 805
    for label, color in badges:
        text_w = int(draw.textlength(label, font=font(23, True))) + 34
        draw.rounded_rectangle((bx, 58, bx + text_w, 108), radius=25, fill=color,
                               outline=(255, 239, 193, 190), width=2)
        draw.text((bx + 17, 67), label, font=font(23, True), fill=(255, 248, 226, 255))
        bx += text_w + 12
    draw.text((808, 130), f"节奏定位：{level['phase']}", font=font(24), fill=(255, 179, 119, 245))

    draw_board(card, level)

    # Right information panel
    px, py, pw, ph = 890, 225, 495, 1360
    draw.rounded_rectangle((px, py, px + pw, py + ph), radius=32, fill=(6, 22, 49, 218),
                           outline=(90, 214, 236, 175), width=3)
    cursor_y = py + 28
    draw.text((px + 28, cursor_y), "关卡目标", font=font(32, True), fill=(255, 213, 100, 255))
    cursor_y += 52
    for line in level["goals"]:
        cursor_y = draw_wrapped(draw, (px + 30, cursor_y), line, font(25, True),
                                (242, 248, 255, 250), pw - 58, 38) + 8

    cursor_y += 12
    draw.line((px + 26, cursor_y, px + pw - 26, cursor_y), fill=(90, 176, 199, 110), width=2)
    cursor_y += 22
    draw.text((px + 28, cursor_y), "核心机制", font=font(30, True), fill=(255, 213, 100, 255))
    cursor_y += 48
    for item in level["new_elements"]:
        draw.rounded_rectangle((px + 28, cursor_y, px + pw - 28, cursor_y + 43), radius=18,
                               fill=(20, 92, 108, 175))
        draw.text((px + 44, cursor_y + 8), item, font=font(22, True), fill=(216, 251, 255, 255))
        cursor_y += 53

    cursor_y += 14
    draw.text((px + 28, cursor_y), "Boss 技能", font=font(30, True), fill=(255, 213, 100, 255))
    cursor_y += 48
    cursor_y = draw_wrapped(draw, (px + 30, cursor_y), level["boss_skills"], font(23),
                            (230, 236, 255, 240), pw - 58, 34) + 10

    draw.text((px + 28, cursor_y), "初始补给", font=font(28, True), fill=(255, 213, 100, 255))
    cursor_y += 44
    draw.text((px + 30, cursor_y), f"星核能量 {level['energy']}% · 道具 {level['tools']}",
              font=font(22), fill=(214, 243, 250, 245))
    cursor_y += 50

    draw.line((px + 26, cursor_y, px + pw - 26, cursor_y), fill=(90, 176, 199, 110), width=2)
    cursor_y += 22
    draw.text((px + 28, cursor_y), "三星目标", font=font(30, True), fill=(255, 213, 100, 255))
    cursor_y += 48
    star_colors = [(196, 225, 244, 255), (113, 231, 255, 255), (255, 214, 102, 255)]
    for i, item in enumerate(level["stars"]):
        draw.rounded_rectangle((px + 28, cursor_y, px + pw - 28, cursor_y + 43), radius=16,
                               fill=(24, 38, 80, 170))
        draw.text((px + 42, cursor_y + 7), item, font=font(21, True), fill=star_colors[i])
        cursor_y += 51

    cursor_y += 12
    draw.text((px + 28, cursor_y), "设计意图", font=font(30, True), fill=(255, 213, 100, 255))
    cursor_y += 48
    draw_wrapped(draw, (px + 30, cursor_y), level["intent"], font(22),
                 (236, 240, 255, 240), pw - 58, 34)

    draw.text((65, 1574), "星核消消炮 · 关卡可视化提案  |  仅设计审图，尚未接入游戏逻辑",
              font=font(22), fill=(198, 212, 240, 190))
    return card.convert("RGB")


def draw_overview() -> Image.Image:
    width, height = 1700, 2450
    image = gradient_background((width, height))
    draw = ImageDraw.Draw(image, "RGBA")

    draw.text((76, 52), "云端藤塔 · 原创 10 关 + 原测试 Boss", font=font(64, True),
              fill=(255, 222, 126, 255))
    draw.text((80, 142), "借鉴《开心消消乐》的“主旋律 + 次旋律、单元素引导、难度起伏、先开图再变奏”方法",
              font=font(29), fill=(188, 226, 255, 235))

    # Difficulty curve
    chart_x, chart_y, chart_w, chart_h = 90, 245, 1520, 360
    draw.rounded_rectangle((chart_x, chart_y, chart_x + chart_w, chart_y + chart_h), radius=34,
                           fill=(6, 22, 52, 215), outline=(91, 215, 239, 180), width=3)
    draw.text((chart_x + 28, chart_y + 20), "原创 10 关 + 测试 Boss 难度曲线", font=font(32, True),
              fill=(255, 214, 102, 255))
    points = []
    chart_step = (chart_w - 180) / max(1, len(LEVELS) - 1)
    for i, level in enumerate(LEVELS):
        x = chart_x + 90 + i * chart_step
        y = chart_y + chart_h - 56 - (level["difficulty"] / 5.0) * 220
        points.append((x, y))
    for a, b in zip(points, points[1:]):
        draw.line((a, b), fill=(83, 230, 255, 235), width=8)
    for i, (point, level) in enumerate(zip(points, LEVELS)):
        x, y = point
        color = (255, 213, 102, 255) if level["level"] in (5, 10, 11) else (89, 230, 255, 255)
        draw.ellipse((x - 18, y - 18, x + 18, y + 18), fill=color,
                     outline=(255, 250, 220, 255), width=4)
        draw.text((x - 16, y + 27), str(level["level"]), font=font(24, True),
                  fill=(240, 246, 255, 245))
        draw.text((x - 42, chart_y + chart_h - 45), level["phase"][:4], font=font(20),
                  fill=(188, 212, 240, 225))

    # Table rows
    table_y = 665
    draw.text((92, table_y), "关卡结构与推进逻辑", font=font(38, True), fill=(255, 214, 102, 255))
    table_y += 64
    headers = ["关", "关卡名", "主目标", "核心机制", "阶段"]
    col_x = [105, 220, 510, 1060, 1450]
    for x, label in zip(col_x, headers):
        draw.text((x, table_y), label, font=font(25, True), fill=(151, 218, 243, 255))
    table_y += 48
    for level in LEVELS:
        row_h = 116
        draw.rounded_rectangle((84, table_y, 1616, table_y + row_h - 10), radius=20,
                               fill=(11, 28, 66, 185) if level["level"] % 2 else (20, 31, 76, 185),
                               outline=(74, 112, 150, 90), width=2)
        draw.text((110, table_y + 24), f"{level['level']:02d}", font=font(39, True),
                  fill=(255, 213, 102, 255))
        draw.text((220, table_y + 16), level["title"], font=font(28, True), fill=(244, 248, 255, 255))
        draw.text((220, table_y + 58), f"{level['time']}秒 · Boss {level['boss']} · 难度 {level['difficulty']:.1f}",
                  font=font(20), fill=(182, 216, 241, 230))
        goal = level["goals"][0].replace("主目标：", "")
        draw_wrapped(draw, (510, table_y + 26), goal, font(23, True),
                     (225, 241, 255, 245), 500, 32)
        mechanism = " / ".join(level["new_elements"][:2])
        draw_wrapped(draw, (1060, table_y + 26), mechanism, font(21),
                     (205, 239, 250, 240), 350, 31)
        draw.text((1450, table_y + 30), level["phase"], font=font(22, True),
                  fill=(255, 174, 106, 245))
        table_y += row_h

    # Principles
    principles_y = table_y + 42
    draw.text((92, principles_y), "从《开心消消乐》关卡方法转译出的四条原则",
              font=font(36, True), fill=(255, 214, 102, 255))
    cards = [
        ("主旋律清晰", "每关只突出 1 个主要目标，其余元素服务主目标。"),
        ("先爽快再推进", "先给开放区与开图反馈，再逐步收紧障碍。"),
        ("新元素轻教学", "木箱、黑雾、冰块、藤蔓逐类引入。"),
        ("难度有呼吸", "第 5 关形成峰值，第 6 关回落为轻谜题。"),
    ]
    for i, (title, body) in enumerate(cards):
        x = 88 + (i % 2) * 790
        y = principles_y + 70 + (i // 2) * 100
        draw.rounded_rectangle((x, y, x + 746, y + 78), radius=22, fill=(17, 43, 82, 195),
                               outline=(96, 202, 230, 120), width=2)
        draw.text((x + 22, y + 11), title, font=font(25, True), fill=(255, 220, 125, 255))
        draw.text((x + 185, y + 13), body, font=font(22), fill=(222, 240, 252, 238))

    return image.convert("RGB")


def main() -> None:
    cards: list[Image.Image] = []
    for level in LEVELS:
        card = draw_card(level)
        cards.append(card)
        card.save(OUT / f"level_{level['level']:02d}_{level['title']}.png")

    overview = draw_overview()
    overview.save(OUT / "overview.png")

    thumb_w, thumb_h = 460, 524
    gap = 24
    columns = 4
    rows = math.ceil(len(cards) / columns)
    sheet_w = 48 * 2 + thumb_w * columns + gap * (columns - 1)
    sheet_h = 118 + rows * thumb_h + gap * (rows - 1) + 40
    sheet = gradient_background((sheet_w, sheet_h))
    sd = ImageDraw.Draw(sheet, "RGBA")
    sd.text((48, 28), "云端藤塔 · 10 关原创 + 1 关原测试 Boss", font=font(44, True),
            fill=(255, 222, 126, 255))
    for index, card in enumerate(cards):
        thumb = card.resize((thumb_w, thumb_h), Image.Resampling.LANCZOS)
        x = 48 + (index % columns) * (thumb_w + gap)
        y = 108 + (index // columns) * (thumb_h + gap)
        sheet.paste(thumb, (x, y))
    sheet.convert("RGB").save(OUT / "contact_sheet.png")
    print(f"Generated {len(cards)} level cards + overview + contact sheet in {OUT}")


if __name__ == "__main__":
    main()
