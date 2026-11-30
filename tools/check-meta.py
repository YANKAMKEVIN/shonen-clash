#!/usr/bin/env python3
"""Vérifie que chaque fichier ou dossier de Assets/ a son .meta, et que chaque .meta a son fichier.

Un fichier sans .meta reçoit un nouveau GUID à chaque import (références cassées entre machines) ; un .meta orphelin
traîne un GUID mort. Unity ignore les noms cachés (« .xxx »), ceux qui finissent par « ~ » et les fichiers .tmp :
ils sont ignorés ici aussi. Usage : tools/check-meta.py [racine du projet]   (code de sortie 1 en cas d'écart)
"""
import os
import sys


def ignored(name):
    return name.startswith('.') or name.endswith('~') or name.lower().endswith('.tmp') or name.lower() == 'cvs'


def check(root):
    assets = os.path.join(root, 'Assets')
    missing, orphans, empty_dirs = [], [], []
    for current, dirs, files in os.walk(assets):
        dirs[:] = [d for d in dirs if not ignored(d)]
        names = set(dirs) | {f for f in files if not ignored(f)}
        for name in sorted(names):
            if name.endswith('.meta'):
                target = name[:-5]
                if target not in names:
                    rel = os.path.relpath(os.path.join(current, name), root)
                    # Dossier vide : git ne garde pas les dossiers vides, seul leur .meta arrive au clone (avertissement).
                    if is_folder_meta(os.path.join(current, name)):
                        empty_dirs.append(rel)
                    else:
                        orphans.append(rel)
            elif name + '.meta' not in names:
                missing.append(os.path.relpath(os.path.join(current, name), root))
    return missing, orphans, empty_dirs


def is_folder_meta(path):
    try:
        with open(path, encoding='utf-8', errors='replace') as f:
            return 'folderAsset: yes' in f.read()
    except OSError:
        return False


def main():
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
    missing, orphans, empty_dirs = check(os.path.abspath(root))
    for p in empty_dirs:
        print('avertissement : .meta de dossier sans dossier (dossier vide, absent de git) : ' + p)
    for p in missing:
        print('sans .meta : ' + p)
    for p in orphans:
        print('.meta orphelin : ' + p)
    if missing or orphans:
        print('%d fichier(s) sans .meta, %d .meta orphelin(s)' % (len(missing), len(orphans)))
        return 1
    print('OK : chaque fichier de Assets/ a son .meta')
    return 0


if __name__ == '__main__':
    sys.exit(main())
