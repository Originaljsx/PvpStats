"""Point repo.json at a published release. Usage: update_repo_json.py <version> [unix time]"""
import json
import sys
import time

version = sys.argv[1]
updated = int(sys.argv[2]) if len(sys.argv) > 2 else int(time.time())

with open('PvpStats/PvpStatsPlus.json', encoding='utf-8') as f:
    manifest = json.load(f)
with open('repo.json', encoding='utf-8') as f:
    repo = json.load(f)

entry = repo[0]
for key in ('Name', 'Description', 'Punchline', 'Changelog', 'Tags', 'IconUrl'):
    if key in manifest:
        entry[key] = manifest[key]
entry['AssemblyVersion'] = version
entry['LastUpdate'] = updated
link = f"{entry['RepoUrl']}/releases/download/dev-{version}/latest.zip"
for key in ('DownloadLinkInstall', 'DownloadLinkTesting', 'DownloadLinkUpdate'):
    entry[key] = link

with open('repo.json', 'w', encoding='utf-8', newline='\n') as f:
    json.dump(repo, f, indent=2, ensure_ascii=False)
    f.write('\n')
