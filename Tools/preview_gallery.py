import argparse
import io
import os
import stat
import time
import zipfile
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
DELEGATION = Path("HouseSim/screenshots/Delegation")
APARTMENT = Path("HouseSim/screenshots/Handover")
CONCEPTS = Path("docs/concepts")
JPEG_SUFFIXES = (".jpg", ".jpeg")
GROUPS = (
    ("schedule", "v0.2 · 委派贴砖", DELEGATION, {
        "Schedule.png": "第 0 步 · 委派师傅", "Waiting.png": "第 2 步 · 配件已到，墙砖未到",
        "WallEmpty.png": "开工前 · 毛坯西墙", "WallFirst.png": "等料 · 已贴一格",
        "WallPlan.png": "图纸 · 已贴三格", "WallHalf.png": "现场 · 已贴三格",
        "WallDone.png": "现场 · 六格完工", "Invoice.png": "第 7 步 · 贴砖账单",
    }),
    ("game", "交付毛坯与样板 · 校准时截图", APARTMENT, {
        "Plan.png": "交付毛坯 · 全屋平面图", "PlanStructure.png": "图纸 · 过道东口梁",
        "PartitionPlan.png": "图纸 · 卫生间 A 洗手池隔断",
        "Entry.png": "入户视角",
        "Living.png": "客厅", "Kitchen.png": "厨房",
        "BedroomA.png": "卧室 A", "BedroomB.png": "卧室 B", "BedroomC.png": "卧室 C",
        "BathroomA.png": "卫生间 A · 隔断", "RisersA.png": "卫生间 A · 双立管与低台",
        "BathroomB.png": "卫生间 B · 毛坯", "Balcony.png": "未封阳台",
        "NorthWindow.png": "北窗深台", "Concrete.png": "混凝土表面",
        "LivingBeams.png": "客厅 · 西沿与玄关梁",
        "CorridorBeams.png": "过道 · 分段梁底", "KitchenRiser.png": "厨房 · 东北立管（推定）",
        "MapDetail.png": "样板 · 卫生间 B 详图", "Detail.png": "样板 · 浴室柜",
        "Tools.png": "样板 · 西墙六格",
        "VanityDark.png": "样板 · 关灯", "VanityTorch.png": "样板 · 手电照明",
    }),
    ("originals", "从毛坯到入住", CONCEPTS, {
        "Overview.jpg": "六图总览",
        "C01.jpg": "毛坯 · 过道借光", "C02.jpg": "毛坯 · 手电检查管口",
        "C03.jpg": "施工 · 材料进场", "C04.jpg": "施工 · 北墙铺贴",
        "C05.jpg": "入住 · 暖白砖与浅木柜", "C06.jpg": "入住 · 拉开抽屉",
    }),
    ("stages", "拆改与水电", CONCEPTS, {
        "C07.jpg": "图纸选墙", "C08.jpg": "拆隔墙", "C09.jpg": "按线砌墙",
        "C10.jpg": "水电开槽", "C11.jpg": "打孔", "C12.jpg": "水电布管", "C13.jpg": "穿线",
    }),
)

PAGE = """<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>首套住宅 · v0.2 委派贴砖 · House Sim 私有图册</title>
<style>
html{scroll-padding-top:16px}
body{margin:auto;padding:clamp(20px,4vw,52px) 4% 64px;max-width:1160px;background:#f6f6f1;color:#1c332e;font:16px/1.6 system-ui,"Microsoft YaHei",sans-serif}
header,nav,.heading,figcaption{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:6px 18px}
header{gap:18px}small{color:#536961;font-size:.85rem}header small{letter-spacing:.09em}
h1,h2,h3{margin:0;line-height:1.35}h1{font-size:clamp(2rem,5vw,3rem)}h2{font-size:1.5rem}h3{font-size:1.1rem;margin:24px 0 12px}
h1 span{vertical-align:middle;font-size:.9rem;font-weight:600;background:#dcece3;color:#165c4c;border-radius:20px;padding:5px 12px}
a,summary{color:#126453;text-underline-offset:4px;cursor:pointer}a:hover,summary:hover{color:#963e1c}
:focus-visible{outline:3px solid #ce6b35;outline-offset:2px}
.bundle{display:grid;gap:4px;text-align:center}.bundle a{background:#15594c;color:white;border-radius:10px;text-decoration:none;padding:11px 18px}
.bundle a:hover{background:#0a4538}
nav{justify-content:start;margin-top:24px;border-block:1px solid #cbd6cd;column-gap:clamp(12px,4vw,36px)}
nav a{padding:13px 0;font-weight:600;text-decoration:none}nav a:hover{text-decoration:underline}
section{margin-top:30px}.heading{margin-bottom:16px}#history{border-top:1px solid #cbd6cd;margin-top:48px;padding-top:28px}
.grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:20px}
figure,.empty{margin:0;border:1px solid #dce3da;background:white;border-radius:14px;box-shadow:0 3px 10px #17342b08}
figure{display:flex;flex-direction:column;min-width:0}.empty{padding:24px;color:#536961;text-align:center}
.photo{display:grid;place-items:center;flex:1;background:#e9eee9;border-radius:13px 13px 0 0;overflow:hidden;cursor:zoom-in}
img{display:block;width:100%;height:auto}figcaption{padding:4px 16px;font-weight:600}figcaption a,summary{padding:10px 0}
figcaption a{font-size:.9rem;font-weight:400}figcaption small{margin-left:10px;font-weight:400;overflow-wrap:anywhere}
.plan,.empty,details{grid-column:1/-1}details figure{max-width:740px;margin:8px auto}
.private,.missing{display:none}#compare:target .plan,#compare:target .empty{grid-column:auto}
#compare:target .missing{display:grid;place-items:center}
#compare:target .private{display:flex;background:#fff9ec;border-color:#decbaa;color:#774b28}
#compare:target .private .photo{background:#f5efdf var(--original) center/contain no-repeat;aspect-ratio:4/3}
@media(max-width:720px){
  .grid{grid-template-columns:minmax(0,1fr);gap:14px}nav,figcaption{font-size:.9rem}nav{justify-content:space-between}
  figcaption{padding:4px 12px}section{margin-top:22px}.bundle{width:100%}
}
</style>
</head><body>
<header><div><small>HOUSE SIM　/　私有图册</small><h1>首套住宅 <span>v0.2 委派贴砖</span></h1></div>"""

REFERENCE = """<figure class="private" style="--original:url('house.jpeg')">
<a class="photo" href="house.jpeg" aria-label="查看私有户型原图大图"></a>
<figcaption>私有户型原图 · 非实机<a href="#game">收起原图</a></figcaption></figure>"""


def read_image(folder, name):
    path = ROOT
    try:
        for part in (*folder.parts, name):
            path /= part
            info = path.lstat()
            attributes = getattr(info, "st_file_attributes", 0)
            if stat.S_ISLNK(info.st_mode) or attributes & stat.FILE_ATTRIBUTE_REPARSE_POINT:
                return None
        if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1 or str(path.resolve(strict=True)) != str(path):
            return None
        with path.open("rb") as source:
            if not os.path.samestat(info, os.fstat(source.fileno())):
                return None
            data = source.read()
        signature = b"\xff\xd8\xff" if name.endswith(JPEG_SUFFIXES) else b"\x89PNG\r\n\x1a\n"
        return data if data.startswith(signature) else None
    except OSError:
        return None


def card(name, title):
    layout = ' class="plan"' if name == "Plan.png" else ""
    loading = "eager" if name == "Plan.png" else "lazy"
    figure = (f'<figure{layout}><a class="photo" href="{name}">'
              f'<img loading="{loading}" src="{name}" alt="{title}"></a>'
              f'<figcaption><span>{title}<small>{Path(name).stem}</small></span>'
              f'<a href="{name}" download>下载</a></figcaption></figure>')
    if name == "Overview.jpg":
        return f"<details><summary>六图总览</summary>{figure}</details>"
    return figure


def gallery_page(routes):
    action = ""
    if "/gallery.zip" in routes:
        size = len(routes["/gallery.zip"][1]) / 1_000_000
        action = (f'<div class="bundle"><a href="gallery.zip" download>下载图集 · ZIP {size:.1f} MB</a>'
                  '<small>仅含游戏截图与历史概念，不含私有原图</small></div>')
    links, sections, history = [], [], []
    for anchor, heading, folder, pictures in GROUPS:
        cards = [card(name, title) for name, title in pictures.items() if "/" + name in routes]
        if folder in (APARTMENT, DELEGATION):
            links.append(f'<a href="#{anchor}">{heading}</a>')
            count = len(cards)
            if not cards:
                cards.append(f'<p class="empty">暂无{heading}截图</p>')
            comparison = ""
            if folder == APARTMENT and "/house.jpeg" in routes:
                links.append('<a href="#compare">私有原图对照</a>')
                comparison = ' id="compare"'
                if count and "/Plan.png" not in routes:
                    cards.insert(0, '<p class="empty missing">暂无游戏内平面图</p>')
                cards.insert(1, REFERENCE)
            sections.append(f'<section id="{anchor}"><div class="heading"><h2>{heading}</h2>'
                            f'<small>团结引擎实机 · {count} 张</small></div>'
                            f'<div class="grid"{comparison}>{"".join(cards)}</div></section>')
        elif cards:
            history.append(f'<h3 id="{anchor}">{heading}</h3><div class="grid">{"".join(cards)}</div>')
    if history:
        links.append('<a href="#history">历史概念</a>')
        sections.append('<section id="history"><div class="heading"><h2>历史概念</h2>'
                        '<small>卫生间 · Blender 概念渲染，非游戏截图</small></div>'
                        f'{"".join(history)}</section>')
    return (PAGE + f'{action}</header><nav>{"".join(links)}</nav>'
            f'<main>{"".join(sections)}</main></body></html>').encode()


def build_gallery():
    routes = {}
    buffer = io.BytesIO()
    with zipfile.ZipFile(buffer, "w") as archive:
        for anchor, heading, folder, pictures in GROUPS:
            for name in pictures:
                data = read_image(folder, name)
                if data is None:
                    continue
                routes["/" + name] = ("image/jpeg" if name.endswith(JPEG_SUFFIXES) else "image/png", data)
                archive.writestr(f"{folder.name}/{name}", data)
    if routes:
        routes["/gallery.zip"] = ("application/zip", buffer.getvalue())
    original = read_image(Path(), "house.jpeg")
    if original is not None:
        routes["/house.jpeg"] = ("image/jpeg", original)
    routes["/"] = ("text/html; charset=utf-8", gallery_page(routes))
    return routes


class GalleryServer(ThreadingHTTPServer):
    allow_reuse_address = False


class GalleryHandler(BaseHTTPRequestHandler):
    timeout = 15

    def do_GET(self):
        result = self.server.routes.get(self.path)
        if result is None:
            self.send_error(404)
            return
        content_type, body = result
        self.send_response(200)
        self.send_header("Content-Type", content_type)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Cross-Origin-Resource-Policy", "same-origin")
        self.send_header("Content-Security-Policy", "default-src 'none'; img-src 'self'; "
                         "style-src 'unsafe-inline'; frame-ancestors 'none'")
        if content_type == "application/zip":
            self.send_header("Content-Disposition", 'attachment; filename="HouseSim.zip"')
        self.end_headers()
        if self.command == "GET":
            self.wfile.write(body)

    do_HEAD = do_GET


def main():
    parser = argparse.ArgumentParser(description="只读本机图册。图片变更后请重新启动。")
    parser.add_argument("--port", type=int, default=8765, help="回环端口，默认 8765，0 表示自动分配")
    parser.add_argument("--seconds", type=int, default=7200, help="运行秒数，默认 7200")
    args = parser.parse_args()
    if not 0 <= args.port <= 65535 or args.seconds <= 0:
        parser.error("端口须在 0–65535 之间，运行秒数须为正数")
    try:
        server = GalleryServer(("127.0.0.1", args.port), GalleryHandler)
    except OSError as error:
        parser.error(f"无法监听 127.0.0.1:{args.port}，请用 --port 指定其他端口。{error}")
    with server:
        server.routes = build_gallery()
        print(f"http://127.0.0.1:{server.server_port}/  {args.seconds} 秒后退出，Ctrl+C 提前关闭", flush=True)
        deadline = time.monotonic() + args.seconds
        while (remaining := deadline - time.monotonic()) > 0:
            server.timeout = min(remaining, 0.5)
            server.handle_request()


if __name__ == "__main__":
    try:
        main()
    except KeyboardInterrupt:
        pass
