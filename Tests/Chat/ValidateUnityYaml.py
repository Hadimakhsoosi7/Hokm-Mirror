"""Validate Unity YAML syntax; install PyYAML for full parsing.

The built-in regression check runs even when that optional package is absent.
Use --require-yaml in ValidateEmojiKeyboard.py to require the complete parser.
"""
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]


def validate_text_values(source):
    lines = source.splitlines()
    closed_scalar = re.compile(r'^  (?:m_text|originalText): "(?:[^"\\]|\\.)*"\s*$')
    for index, line in enumerate(lines[:-1]):
        if closed_scalar.match(line) and lines[index + 1].startswith('    ') and lines[index + 1].strip():
            assert lines[index + 1].lstrip().startswith('#'), \
                f'Stale text continuation after a closed scalar at line {index + 2}'


def validate_unity_yaml(path, require_parser=False):
    source = path.read_text(encoding='utf-8-sig')
    validate_text_values(source)
    # A local test-only install is supported without changing system Python.
    local = ROOT / 'Temp/YamlValidation'
    if local.exists():
        sys.path.insert(0, str(local))
    try:
        import yaml
    except ModuleNotFoundError:
        if require_parser:
            raise RuntimeError('Full YAML validation requires PyYAML: python -m pip install PyYAML')
        print('NOTE: PyYAML absent; text-continuation regression checked, full parser skipped')
        return
    # Unity declares its !u! tag once for the entire stream, whereas standard
    # YAML limits directives to one document. Only remove these type annotations.
    normalized = re.sub(r'^--- !u!\d+ &\d+(?: stripped)?$', '---', source, flags=re.M)
    count = sum(1 for _ in yaml.safe_load_all(normalized))
    print(f'PASS: full YAML parse, {count} Unity documents')
