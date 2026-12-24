"""Download the openly licensed standing-motion data and record it in mocap_sources.json.

Run:  python -I fetch_mocap.py <assets/mocap folder> [source id ...]
Only data members (.bvh .txt .tsv .csv .md, and .xls tables of numbers) are written. Members of big zips are fetched one by one
with HTTP range requests, so the archives themselves are never stored. Files already present with a
recorded sha256 are kept. Licences were read on each source's own page on 2026-12-23.
"""
import sys, os, io, json, time, hashlib, zipfile, urllib.request, concurrent.futures as cf

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "mocap_sources.json")
UA = {"User-Agent": "Mozilla/5.0 (data fetch script)"}
CCBY = "https://creativecommons.org/licenses/by/4.0/"
CC0 = "https://creativecommons.org/publicdomain/zero/1.0/"
OKEXT = (".bvh", ".txt", ".tsv", ".csv", ".md", ".xls")  # .xls: numbers only, read by our own BIFF parser, never opened in Excel

def get(url, rng=None, tries=4):
    for k in range(tries):
        try:
            h = dict(UA)
            if rng: h["Range"] = "bytes=%d-%d" % rng
            with urllib.request.urlopen(urllib.request.Request(url, headers=h), timeout=120) as r:
                return r.read(), r.headers
        except Exception as e:
            if k == tries - 1: raise
            time.sleep(2 + 3 * k)

class Remote(io.RawIOBase):
    def __init__(s, u):
        s.u, s.p = u, 0
        s.n = int(get(u, (0, 0))[1]["Content-Range"].split("/")[1])
    def seek(s, o, w=0):
        s.p = o if w == 0 else (s.p + o if w == 1 else s.n + o); return s.p
    def tell(s): return s.p
    def seekable(s): return True
    def readable(s): return True
    def readinto(s, b):
        if s.p >= s.n or not len(b): return 0
        d = get(s.u, (s.p, min(s.p + len(b), s.n) - 1))[0]
        b[:len(d)] = d; s.p += len(d); return len(d)

def members(url, want):
    """want(name) -> local relative path or None; yields (relative, bytes, member name)."""
    z = zipfile.ZipFile(io.BufferedReader(Remote(url), 1 << 20))
    for i in z.infolist():
        rel = want(i.filename)
        if rel: yield rel, z.read(i), i.filename

CMU = {
 "40_10": "wait for bus", "40_11": "wait for bus", "77_02": "standing", "82_08": "stand still; casual walk forward",
 "111_28": "standing still", "113_21": "standing still", "137_28": "Normal Wait", "137_41": "Strong Man Wait",
 "137_19": "Gangly Teen Wait", "140_06": "idle", "140_07": "idle", "141_20": "waiting",
 "18_08": "conversation, explain with hand gestures (subject A)", "19_08": "conversation, explain with hand gestures (subject B)"}

SOURCES = [
 dict(id="cmu_stand", source="CMU Graphics Lab Motion Capture Database, BVH conversion by B. Hahne (cgspeed)",
  source_page="http://mocap.cs.cmu.edu/", license="CMU: free for all uses, may be included in commercially sold products; the data itself may not be resold",
  license_url="http://mocap.cs.cmu.edu/", license_note="read on the source's home page through web.archive.org (site timed out) and in READMEFIRST.txt of the BVH mirror",
  attribution="The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217. (requested, not required)"),
 dict(id="duarte_balance", source="Santos, Fukuchi, Fukuchi & Duarte 2017, figshare", source_page="https://doi.org/10.6084/m9.figshare.4525082",
  license="CC0 1.0", license_url=CC0, license_note="shown as CC0 on the figshare item page",
  attribution="none required; cite: dos Santos DA, Fukuchi CA, Fukuchi RK, Duarte M. 2017. A data set with kinematic and ground reaction forces of human balance. PeerJ 5:e3626"),
 dict(id="100style_idle", source="The 100STYLE Dataset - Ian Mason", source_page="https://zenodo.org/records/8127870",
  license="CC BY 4.0", license_url=CCBY, attribution="The 100STYLE Dataset - Ian Mason (CC BY 4.0)"),
 dict(id="oslo_standstill", source="Oslo Standstill Database: Championship of Standstill 2012 and 2018, Sverm 2011 (fourMs Lab, University of Oslo)",
  source_page="https://zenodo.org/records/21986172 ; https://zenodo.org/records/21986369 ; https://zenodo.org/records/22045683", license="CC BY 4.0", license_url=CCBY,
  attribution="Jensenius, Zelechowska, Gonzalez-Sanchez: Championship of Standstill 2012 / 2018; Jensenius & Bjerkestrand: Sverm 2011. fourMs Lab, University of Oslo (CC BY 4.0)"),
 dict(id="hagio_breath", source="Hagio, Obata & Nakazawa 2019, Dryad", source_page="https://doi.org/10.5061/dryad.15b00t8 ; https://zenodo.org/records/5013552",
  license="CC0 1.0", license_url=CC0, attribution="none required; cite: Hagio K, Obata H, Nakazawa K. Effects of breathing movement on the reduction of postural sway during postural-cognitive dual tasking"),
]

def jobs(sid):
    """list of (relative path, url, what, loader) ; loader None = plain download"""
    if sid == "cmu_stand":
        for n, w in CMU.items():
            yield n + ".bvh", "https://raw.githubusercontent.com/meshula/cmu-mocap/master/data/%03d/%s.bvh" % (int(n.split("_")[0]), n), w
        yield "READMEFIRST.txt", "https://raw.githubusercontent.com/meshula/cmu-mocap/master/READMEFIRST.txt", "release notes with CMU's terms"
    if sid == "duarte_balance":
        d = json.loads(get("https://api.figshare.com/v2/articles/4525082")[0])
        f = {x["name"]: x["download_url"] for x in d["files"]}
        yield "PDSinfo.txt", f["PDSinfo.txt"], "subject and trial metadata"
        for k in range(1, 28):
            for t in (1, 2):
                for e, w in (("mkr", "42 markers, m, 100 Hz"), ("grf", "two force plates")):
                    n = "PDS%02dOR%d%s.txt" % (k, t, e)
                    if n in f: yield n, f[n], "young subject %d, 60 s quiet standing, eyes open, rigid surface, trial %d: %s" % (k, t, w)

ZIPS = {
 "100style_idle": [("https://zenodo.org/api/records/8127870/files/100STYLE.zip/content",
    lambda n: None if "__MACOSX" in n else os.path.basename(n) if n.endswith(("_ID.bvh", "Frame_Cuts.csv", "Dataset_List.csv")) else None,
    "idle clip of one actor in this style, Xsens, 60 fps")],
 "oslo_standstill": [
   ("https://zenodo.org/api/records/21986172/files/Standstill2012.zip/content", lambda n: "2012/" + os.path.basename(n) if "/mocap_data/" in n and n.endswith(".tsv") else None, "head marker per person, 100 Hz, mm, 6 min told to stand still"),
   ("https://zenodo.org/api/records/21986369/files/Standstill2018.zip/content", lambda n: "2018/" + os.path.basename(n) if ("/mocap_data/" in n or n.endswith(("participant_marker_key.tsv", "segments.tsv"))) and n.endswith(".tsv") else None, "head marker per person, 200 Hz, mm, 500 s told to stand still"),
   ("https://zenodo.org/api/records/22045683/files/Sverm2011.zip/content", lambda n: "sverm2011/" + os.path.basename(n) if n.endswith(".tsv") else None, "two people, up to 19 markers each, 100 Hz, mm, 10 min standstill or slow exercises")],
 "hagio_breath": [
   ("https://zenodo.org/api/records/5013552/files/Breath_data.zip/content", lambda n: None if "__MACOSX" in n or n.endswith("/") else "breath/" + os.path.basename(n), "breathing movement (chest markers) in quiet standing and with mental arithmetic"),
   ("https://zenodo.org/api/records/5013552/files/Angle_data.zip/content", lambda n: None if "__MACOSX" in n or n.endswith("/") else "angle/" + os.path.basename(n), "ankle, knee and hip angles")],
}

def main():
    root = sys.argv[1]; only = sys.argv[2:]
    man = json.load(open(OUT, encoding="utf8")) if os.path.exists(OUT) else {"schema": 1, "assets_root": "assets/mocap/ (paths below are relative to it)", "sources": []}
    for s in SOURCES:
        if only and s["id"] not in only: continue
        folder = os.path.join(root, s["id"]); os.makedirs(folder, exist_ok=True)
        old = next((x for x in man["sources"] if x["id"] == s["id"]), {"files": []})
        have = {f["path"]: f for f in old["files"]}; files = []
        def save(rel, data, url, what, member=None):
            assert ".." not in rel and rel.lower().endswith(OKEXT), rel
            p = os.path.join(folder, *rel.split("/")); os.makedirs(os.path.dirname(p), exist_ok=True)
            open(p, "wb").write(data)
            e = {"path": s["id"] + "/" + rel, "url": url, "bytes": len(data), "sha256": hashlib.sha256(data).hexdigest(), "what": what}
            if member: e["zip_member"] = member
            return e
        def one(j):
            rel, url, what = j
            k = s["id"] + "/" + rel
            if k in have and os.path.exists(os.path.join(root, k)): return have[k]
            return save(rel, get(url)[0], url, what)
        with cf.ThreadPoolExecutor(6) as ex:
            files += list(ex.map(one, jobs(s["id"])))
        for url, want, what in ZIPS.get(s["id"], []):
            def w2(n):
                r = want(n)
                if r and not r.lower().endswith(OKEXT): print("skipped by type:", n); return None
                return r
            for rel, data, m in members(url, w2): files.append(save(rel, data, url, what, m))
        e = dict(id=s["id"], kind="mocap", **{k: v for k, v in s.items() if k != "id"}, folder=s["id"], fetched=time.strftime("%Y-%m-%d"), total_bytes=sum(f["bytes"] for f in files), files=files)
        man["sources"] = [x for x in man["sources"] if x["id"] != s["id"]] + [e]
        man["generated"] = time.strftime("%Y-%m-%d %H:%M:%S"); man["total_bytes"] = sum(x["total_bytes"] for x in man["sources"])
        json.dump(man, open(OUT, "w", encoding="utf8"), indent=1, ensure_ascii=False)
        print(s["id"], len(files), "files", round(e["total_bytes"] / 1e6, 1), "MB", flush=True)
main()
