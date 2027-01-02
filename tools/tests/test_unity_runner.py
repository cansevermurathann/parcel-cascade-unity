"""Protocol tests with simulated process/XML responses, never Unity execution."""
import json
import importlib.util
from pathlib import Path
import subprocess
import tempfile
import unittest

spec = importlib.util.spec_from_file_location('unity_runner', Path(__file__).resolve().parents[1] / 'run_unity_tests.py')
runner = importlib.util.module_from_spec(spec)
spec.loader.exec_module(runner)
GOOD = '<test-run result="Passed" total="1" passed="1" failed="0"><test-case result="Passed" name="expected case" classname="ParcelCascade.Specifications.UnityCoreTests" /></test-run>'


class RunnerTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        self.editor = self.root / 'Editor with spaces'
        self.editor.touch()
        (self.root / 'tools').mkdir()
        self.manifest = {'schema': 1, 'assembly': 'ParcelCascade.Tests',
                         'fixture': 'ParcelCascade.Specifications.UnityCoreTests', 'tests': ['expected case']}
        (self.root / 'tools/unity_expected_tests.json').write_text(json.dumps(self.manifest))
        (self.root / 'ProjectSettings').mkdir()
        (self.root / 'ProjectSettings/ProjectVersion.txt').write_text('m_EditorVersion: baseline')

    def invoke(self, xml=GOOD, code=0, exception=None):
        def launch(command, **kwargs):
            self.assertIsInstance(command, list)
            self.assertEqual(command[0], str(self.editor.resolve()))
            self.assertNotIn('-quit', command)
            self.assertEqual(command[command.index('-testPlatform') + 1], 'EditMode')
            self.assertNotIn('shell', kwargs)
            self.assertEqual(command[command.index('-assemblyNames') + 1], 'ParcelCascade.Tests')
            if exception:
                raise exception
            if xml is not None:
                Path(command[command.index('-testResults') + 1]).write_text(xml, encoding='utf-8')
            return subprocess.CompletedProcess(command, code)
        return runner.run_tests(self.editor, self.root, self.root / 'evidence', launch=launch)

    def test_valid_evidence(self):
        report, folder = self.invoke()
        self.assertTrue(report['passed'])
        self.assertEqual(report['tests']['total'], 1)
        self.assertTrue((folder / 'report.json').is_file())

    def test_nonzero_even_with_passing_xml(self):
        self.assertFalse(self.invoke(code=1)[0]['passed'])

    def test_missing_and_malformed_xml(self):
        for xml in (None, '<broken'):
            with self.subTest(xml=xml):
                self.assertFalse(self.invoke(xml=xml)[0]['passed'])

    def test_empty_failed_skipped_and_inconsistent_counts(self):
        for xml in (GOOD.replace('total="1"', 'total="0"'),
                    GOOD.replace('result="Passed"', 'result="Failed"'),
                    GOOD.replace('<test-case result="Passed"', '<test-case result="Skipped"'),
                    GOOD.replace('passed="1"', 'passed="0"'),
                    GOOD.replace('<test-case result="Passed" name="expected case" classname="ParcelCascade.Specifications.UnityCoreTests" />', ''),
                    GOOD.replace('total="1"', 'total="oops"')):
            with self.subTest(xml=xml):
                self.assertFalse(self.invoke(xml=xml)[0]['passed'])

    def test_timeout_and_launch_failure(self):
        for error in (subprocess.TimeoutExpired('editor', 1), PermissionError('blocked')):
            with self.subTest(error=error):
                self.assertFalse(self.invoke(exception=error)[0]['passed'])

    def test_old_success_cannot_validate_new_run(self):
        first, folder1 = self.invoke()
        second, folder2 = self.invoke(xml=None)
        self.assertTrue(first['passed'])
        self.assertFalse(second['passed'])
        self.assertNotEqual(folder1, folder2)

    def test_bad_preconditions(self):
        self.editor.unlink()
        with self.assertRaises(ValueError):
            runner.run_tests(self.editor, self.root, self.root / 'evidence')

    def test_unrelated_passing_case_or_fixture_is_rejected(self):
        for xml in (GOOD.replace('expected case', 'unrelated case'),
                    GOOD.replace('ParcelCascade.Specifications.UnityCoreTests', 'Other.Fixture')):
            with self.subTest(xml=xml):
                self.assertFalse(self.invoke(xml=xml)[0]['passed'])

    def test_missing_expected_case_is_rejected(self):
        self.manifest['tests'].append('second expected case')
        (self.root / 'tools/unity_expected_tests.json').write_text(json.dumps(self.manifest))
        self.assertFalse(self.invoke()[0]['passed'])

    def test_duplicate_case_cannot_replace_missing_case(self):
        self.manifest['tests'].append('second expected case')
        (self.root / 'tools/unity_expected_tests.json').write_text(json.dumps(self.manifest))
        case = '<test-case result="Passed" name="expected case" classname="ParcelCascade.Specifications.UnityCoreTests" />'
        xml = GOOD.replace('total="1"', 'total="2"').replace('passed="1"', 'passed="2"').replace(case, case + case)
        self.assertFalse(self.invoke(xml=xml)[0]['passed'])
