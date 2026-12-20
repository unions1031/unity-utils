#!/usr/bin/env python3
# 음성 모델 팩·네이티브 런타임 팩(폴더 + manifest.json, 선택으로 zip)을 명세 파일대로 만드는 도구
"""사용법

    python3 tools/make-voice-pack.py tools/voice-packs/model-ko.json --source <원본 폴더> --out <출력 폴더> [--zip]

- 명세의 files[].from은 --source 기준 경로, to는 팩 안 경로('/' 구분)입니다.
- from 파일의 SHA-256이 명세의 source_sha256과 다르면 멈춥니다(공식 배포물이 맞는지 확인).
- 출력은 <out>/<name>/ 폴더와, --zip이면 <out>/<name>-<version>.zip입니다. zip은 항목 순서와 시각을 고정합니다.
"""
import argparse
import hashlib
import json
import os
import shutil
import sys
import zipfile


def sha256_of(path):
    h = hashlib.sha256()
    with open(path, 'rb') as f:
        for block in iter(lambda: f.read(1 << 20), b''):
            h.update(block)
    return h.hexdigest()


def safe(path):
    parts = path.split('/')
    return path and '\\' not in path and ':' not in path and all(p not in ('', '.', '..') for p in parts)


def main():
    parser = argparse.ArgumentParser(description='음성 팩 만들기')
    parser.add_argument('spec')
    parser.add_argument('--source', required=True)
    parser.add_argument('--out', required=True)
    parser.add_argument('--zip', action='store_true')
    args = parser.parse_args()

    with open(args.spec, encoding='utf-8') as f:
        spec = json.load(f)

    if not safe(spec.get('name', '')) or '/' in spec['name']:
        sys.exit('팩 이름이 잘못됐습니다.')
    pack_dir = os.path.join(args.out, spec['name'])
    if os.path.exists(pack_dir):
        shutil.rmtree(pack_dir)
    os.makedirs(pack_dir)

    files = []
    for item in spec['files']:
        source = os.path.join(args.source, item['from'])
        target_rel = item['to']
        if not safe(target_rel) or target_rel == 'manifest.json':
            sys.exit('팩 안 경로가 잘못됐습니다: ' + target_rel)
        if not os.path.isfile(source):
            sys.exit('원본 파일이 없습니다: ' + item['from'])
        digest = sha256_of(source)
        expected = item.get('source_sha256')
        if expected and expected != digest:
            sys.exit('원본 SHA-256이 명세와 다릅니다: ' + item['from'])
        if not expected:
            print('확인 값 없음(원본 SHA-256 미확인):', item['from'])
        target = os.path.join(pack_dir, *target_rel.split('/'))
        os.makedirs(os.path.dirname(target), exist_ok=True)
        shutil.copyfile(source, target)
        files.append({'path': target_rel, 'size': os.path.getsize(target), 'sha256': digest})

    manifest = {
        'format': 1,
        'name': spec['name'],
        'version': spec['version'],
        'files': files,
        'licenses': spec.get('licenses', []),
    }
    with open(os.path.join(pack_dir, 'manifest.json'), 'w', encoding='utf-8', newline='\n') as f:
        json.dump(manifest, f, ensure_ascii=False, indent=2)
        f.write('\n')
    print('팩 폴더:', pack_dir)

    if args.zip:
        zip_path = os.path.join(args.out, '{}-{}.zip'.format(spec['name'], spec['version']))
        names = ['manifest.json'] + sorted(item['path'] for item in files)
        with zipfile.ZipFile(zip_path, 'w', compression=zipfile.ZIP_DEFLATED) as archive:
            for name in names:
                info = zipfile.ZipInfo(name, date_time=(2026, 1, 1, 0, 0, 0))
                info.compress_type = zipfile.ZIP_DEFLATED
                info.external_attr = 0o644 << 16
                with open(os.path.join(pack_dir, *name.split('/')), 'rb') as f:
                    archive.writestr(info, f.read())
        print('zip:', zip_path)
        print('zip 크기:', os.path.getsize(zip_path))
        print('zip SHA-256:', sha256_of(zip_path))


if __name__ == '__main__':
    main()
