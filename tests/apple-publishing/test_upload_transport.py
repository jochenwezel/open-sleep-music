"""Exercise upload safety without contacting Apple or reading real credentials."""
import contextlib
import hashlib
import importlib.util
import io
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import patch

spec = importlib.util.spec_from_file_location('apple_upload', Path(__file__).resolve().parents[2] / 'tools/Upload-ApplePackages.py')
upload = importlib.util.module_from_spec(spec)
spec.loader.exec_module(upload)


class UploadTransportTests(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.root = Path(self.folder.name)
        self.addCleanup(self.folder.cleanup)
        self.secret = 'synthetic secret/never-log'

    def package(self, name):
        path = self.root / name
        path.write_bytes(b'synthetic package bytes ' + name.encode())
        return {'path': str(path), 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()}

    def request(self, packages, action='Upload'):
        return dict(password=self.secret, account='publisher@example.invalid', action=action,
                    developerDirectory='/test/Xcode/Contents/Developer', packages=packages,
                    reportPath=str(self.root / 'receipt.json'))

    def test_all_hashes_are_checked_before_the_first_upload(self):
        packages = [self.package('first.ipa'), self.package('second.pkg')]
        packages[1]['sha256'] = '0' * 64
        with patch.object(upload.subprocess, 'run') as native:
            with self.assertRaises(ValueError):
                upload.run(self.request(packages))
            native.assert_not_called()

    def test_wrong_extension_never_contacts_apple(self):
        with patch.object(upload.subprocess, 'run') as native:
            with self.assertRaises(ValueError):
                upload.run(self.request([self.package('not-an-app.zip')]))
            native.assert_not_called()

    def test_password_is_only_in_child_environment_and_scrubbed_from_reports(self):
        package = self.package('app.ipa')
        output = self.secret + ' ' + upload.quote(self.secret, safe='')
        completed = subprocess.CompletedProcess([], 0, stdout=output)
        with patch.object(upload.subprocess, 'run', return_value=completed) as native, contextlib.redirect_stdout(io.StringIO()) as console:
            self.assertEqual(0, upload.run(self.request([package])))
        args, options = native.call_args
        self.assertNotIn(self.secret, ' '.join(args[0]))
        self.assertIn('@env:OSM_APPLE_UPLOAD_PASSWORD', args[0])
        # The production helper clears its environment dictionary on completion.
        self.assertNotIn('OSM_APPLE_UPLOAD_PASSWORD', options['env'])
        self.assertNotIn(self.secret, console.getvalue())
        self.assertNotIn(upload.quote(self.secret, safe=''), console.getvalue())
        self.assertNotIn(self.secret, (self.root / 'receipt.json').read_text())

    def test_resume_skips_only_successful_uploads_for_the_same_account_and_hash(self):
        packages = [self.package('first.ipa'), self.package('second.pkg')]
        success = subprocess.CompletedProcess([], 0, stdout='accepted')
        failure = subprocess.CompletedProcess([], 1, stdout='retry later')
        with patch.object(upload.subprocess, 'run', side_effect=[success, failure]) as native, contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(1, upload.run(self.request(packages)))
            self.assertEqual(2, native.call_count)
        with patch.object(upload.subprocess, 'run', return_value=success) as native, contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(0, upload.run(self.request(packages)))
            self.assertEqual(1, native.call_count)
            self.assertIn(packages[1]['path'], native.call_args.args[0])

    def test_invalid_report_path_fails_before_upload(self):
        request = self.request([self.package('app.ipa')])
        request['reportPath'] = str(self.root / 'missing' / 'receipt.json')
        with patch.object(upload.subprocess, 'run') as native:
            with self.assertRaises(ValueError):
                upload.run(request)
            native.assert_not_called()

    def test_receipt_for_another_account_or_hash_does_not_skip_an_upload(self):
        package = self.package('app.ipa')
        success = subprocess.CompletedProcess([], 0, stdout='accepted')
        for account, digest in [('another@example.invalid', package['sha256']), ('publisher@example.invalid', '0' * 64)]:
            with self.subTest(account=account, digest=digest):
                (self.root / 'receipt.json').write_text(json.dumps([dict(action='Upload', exitCode=0, account=account, file='app.ipa', sha256=digest)]))
                with patch.object(upload.subprocess, 'run', return_value=success) as native, contextlib.redirect_stdout(io.StringIO()):
                    self.assertEqual(0, upload.run(self.request([package])))
                    self.assertEqual(1, native.call_count)


if __name__ == '__main__':
    unittest.main()
