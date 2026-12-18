# SPDX-License-Identifier: AGPL-3.0-only
"""Per matrix row, the Passed/Failed counts in this run's committed Release transcripts.

A row names its test classes in filters.txt. A transcript line carries a test's display name only, so a
class contributes both its [Test]/[TestCase] method names and every TestName literal those cases rename
themselves to; a display name is matched whole, or with its "(arguments)" tail removed. Where several rows
prove different clauses out of one class, an entry may narrow it to the methods whose names start with one
of a comma-separated list: "Class:Step_,RunTo_".
"""
import re
import sys

BASE = 'work/m2-tooling-acceptance/evidence/t5/'
CASES = re.compile(
    r'((?:\[(?:Test|TestCase|TestCaseSource|Category|Repeat|Explicit|Timeout)[^\]]*\]\s*)+)'
    r'public\s+(?:async\s+)?(?:void|Task)\s+(\w+)\s*\(', re.S)
NAMED = re.compile(r'TestName\s*=\s*(?:nameof\(\w+\)|"([^"]+)")')
RESULT = re.compile(r'\s*(Passed|Failed|Skipped)\s+(.+?)(?:\s+\[[^\]]*\])?\s*$')

rows = [l.strip().split('|') for l in open(BASE + 'rows/filters.txt') if l.strip()]
transcripts = {}


def lines(project):
    if project not in transcripts:
        with open(f'{BASE}tests-{project}.txt', encoding='utf-8', errors='replace') as file:
            transcripts[project] = file.read().splitlines()
    return transcripts[project]


red = 0
for row, project, *classes in rows:
    names = set()
    for one in classes:
        one, _, only = one.partition(':')
        starts = tuple(p for p in only.split(',') if p)
        source = open(f'tests/Economicon.{project}.Tests/{one}.cs', encoding='utf-8').read()
        for attributes, method in CASES.findall(source):
            if starts and not method.startswith(starts):
                continue
            named = [name for name in NAMED.findall(attributes) if name]
            names.update(named)
            # A method every case of which renames itself never shows under its own name.
            if len(named) < attributes.count('[TestCase') or '[Test]' in attributes:
                names.add(method)
    # A name the source builds by interpolation ("{m}(2 GB)") is matched by its literal parts.
    shapes = [(name, re.compile(re.sub(r'\\\{[^}]*\\\}', '.*', re.escape(name)) + '$'))
              for name in names if '{' in name]
    names -= {name for name, _ in shapes}
    seen, passed, failed, skipped = set(), 0, 0, 0
    for line in lines(project):
        found = RESULT.match(line)
        if not found:
            continue
        name = found.group(2)
        base = name.split('(')[0]
        shaped = [one for one, shape in shapes if shape.match(name)]
        if name not in names and base not in names and not shaped:
            continue
        seen.add(shaped[0] if shaped else base if base in names else name)
        passed += found.group(1) == 'Passed'
        failed += found.group(1) == 'Failed'
        skipped += found.group(1) == 'Skipped'
    red += failed + skipped
    missing = sorted((names | {one for one, _ in shapes}) - seen)
    print(f'{row:6} {project:11} passed={passed:4} failed={failed} skipped={skipped}'
          + (f' NOT RUN: {missing}' if missing else ''))
sys.exit(1 if red else 0)
