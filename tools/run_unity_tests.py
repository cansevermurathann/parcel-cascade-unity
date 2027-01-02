"""Run actual Unity EditMode tests and reject absent/incomplete evidence."""
import argparse
import json
from pathlib import Path
import subprocess
import tempfile
import xml.etree.ElementTree as ET


def verify_results(path, manifest):
    root = ET.parse(path).getroot()
    total = int(root.get('total', '0'))
    passed = int(root.get('passed', '0'))
    cases = list(root.iter('test-case'))
    if (root.tag != 'test-run' or root.get('result') != 'Passed' or total <= 0
            or passed != total or int(root.get('failed', '-1')) != 0
            or len(cases) != total or any(c.get('result') != 'Passed' for c in cases)):
        raise ValueError('Test XML does not prove a nonempty, fully passing run.')
    names = [case.get('name') for case in cases]
    expected = manifest['tests']
    if (len(names) != len(expected) or len(set(names)) != len(names) or set(names) != set(expected)
            or any(case.get('classname') != manifest['fixture'] for case in cases)):
        raise ValueError('Test XML does not contain exactly the expected Parcel Cascade cases/fixture.')
    environment = root.find('environment')
    return {'total': total, 'passed': passed,
            'editor_version': environment.get('unity-version') if environment is not None else None}


def run_tests(editor, project, output, timeout=600, launch=subprocess.run):
    editor, project, output = Path(editor).resolve(), Path(project).resolve(), Path(output).resolve()
    if not editor.is_file():
        raise ValueError('Unity Editor executable was not found.')
    if not (project / 'ProjectSettings/ProjectVersion.txt').is_file():
        raise ValueError('ProjectSettings/ProjectVersion.txt was not found.')
    if timeout <= 0:
        raise ValueError('Timeout must be positive.')
    manifest = json.loads((project / 'tools/unity_expected_tests.json').read_text(encoding='utf-8'))
    if not isinstance(manifest, dict):
        raise ValueError('Expected-test manifest must be an object.')
    names = manifest.get('tests')
    if (manifest.get('schema') != 1 or manifest.get('assembly') != 'ParcelCascade.Tests'
            or manifest.get('fixture') != 'ParcelCascade.Specifications.UnityCoreTests'
            or not isinstance(names, list) or not names or any(not isinstance(n, str) or not n for n in names)
            or len(set(names)) != len(names)):
        raise ValueError('Expected-test manifest is invalid.')
    output.mkdir(parents=True, exist_ok=True)
    # Never reuse previous XML: stale passing results cannot validate a failed launch.
    folder = Path(tempfile.mkdtemp(prefix='editmode-', dir=output))
    results = folder / 'results.xml'
    command = [str(editor), '-batchmode', '-nographics', '-projectPath', str(project),
               '-runTests', '-testPlatform', 'EditMode', '-assemblyNames', manifest['assembly'], '-testResults', str(results),
               '-logFile', str(folder / 'editor.log')]
    report = {'passed': False, 'scope': 'Unity EditMode only; no Play Mode or player build',
              'command': command, 'results': str(results), 'exit_code': None, 'expected_tests': len(names)}
    try:
        with (folder / 'launcher.log').open('w', encoding='utf-8') as log:
            process = launch(command, stdout=log, stderr=subprocess.STDOUT, timeout=timeout, check=False)
        report['exit_code'] = process.returncode
        if process.returncode != 0:
            raise ValueError('Unity process returned a nonzero exit code.')
        report['tests'] = verify_results(results, manifest)
        report['passed'] = True
    except (OSError, ValueError, ET.ParseError, subprocess.TimeoutExpired) as error:
        report['failure'] = type(error).__name__ + ': ' + str(error)
    (folder / 'report.json').write_text(json.dumps(report, indent=2) + '\n', encoding='utf-8')
    return report, folder


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--editor', required=True, help='Path to the activated Unity Editor executable')
    parser.add_argument('--output', type=Path, help='Evidence directory; defaults to ignored Logs/UnityAcceptance')
    parser.add_argument('--timeout', type=int, default=600, help='Editor process timeout in seconds')
    args = parser.parse_args()
    project = Path(__file__).resolve().parents[1]
    try:
        report, folder = run_tests(args.editor, project, args.output or project / 'Logs/UnityAcceptance', args.timeout)
    except (OSError, ValueError) as error:
        parser.exit(2, str(error) + '\n')
    print(json.dumps({'passed': report['passed'], 'report': str(folder / 'report.json')}))
    return 0 if report['passed'] else 1


if __name__ == '__main__':
    raise SystemExit(main())
