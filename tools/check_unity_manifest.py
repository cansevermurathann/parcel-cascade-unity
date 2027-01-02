"""Keep Unity acceptance expectations synchronized with executable C# specifications."""
import argparse
import json
from pathlib import Path
import subprocess
import sys


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dotnet', default='dotnet', help='dotnet executable path')
    parser.add_argument('--write', action='store_true', help='Regenerate the tracked manifest')
    args = parser.parse_args()
    root = Path(__file__).resolve().parents[1]
    path = root / 'tools/unity_expected_tests.json'
    try:
        result = subprocess.run([args.dotnet, 'run', '--no-build', '--project',
            str(root / 'Tests/Headless/ParcelCascade.Headless.csproj'), '--configuration', 'Release',
            '--', '--list-tests'], capture_output=True, text=True, timeout=60, check=True, cwd=root)
        actual = json.loads(result.stdout)
        if args.write:
            path.write_text(json.dumps(actual, indent=2) + '\n', encoding='utf-8')
        elif json.loads(path.read_text(encoding='utf-8')) != actual:
            print('Unity test manifest is stale. Run this command with --write after building Release.', file=sys.stderr)
            return 1
        print('Unity test manifest matches ' + str(len(actual['tests'])) + ' executable specifications.')
        return 0
    except (OSError, ValueError, KeyError, TypeError, subprocess.SubprocessError) as error:
        print('Manifest verification failed: ' + str(error), file=sys.stderr)
        return 1


if __name__ == '__main__':
    raise SystemExit(main())
