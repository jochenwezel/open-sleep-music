#!/usr/bin/env python3
"""Mac-side altool transport. Read credentials from stdin, never argv or a file."""
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
from urllib.parse import quote


def run(request):
    secret = request.pop('password')
    account = request['account']
    action = request['action']
    if action not in {'Probe', 'Validate', 'Upload'}:
        raise ValueError('Unsupported publishing action.')
    if not secret or not account or '\n' in account:
        raise ValueError('A nonempty upload credential is required.')
    environment = os.environ.copy()
    environment['DEVELOPER_DIR'] = request['developerDirectory']
    environment['OSM_APPLE_UPLOAD_PASSWORD'] = secret
    packages = request.get('packages', [])
    if action != 'Probe' and not packages:
        raise ValueError('Supply the exact verified distribution package paths and SHA-256 values.')
    # Verify every input before contacting Apple or starting any upload.
    for package in packages:
        path = Path(package['path'])
        if not path.is_absolute() or path.suffix not in {'.ipa', '.pkg'} or path.is_symlink():
            raise ValueError('Expected an absolute regular IPA or PKG path.')
        if len(package['sha256']) != 64 or hashlib.sha256(path.read_bytes()).hexdigest() != package['sha256']:
            raise ValueError('Distribution package checksum mismatch: ' + path.name)
    report = Path(request['reportPath']) if request.get('reportPath') else None
    if report and (not report.is_absolute() or not report.parent.is_dir() or report.is_symlink()):
        raise ValueError('Expected an absolute report path in an existing directory, without a symlink.')
    # Keep successful upload receipts so retrying after a later failure does not
    # upload the same build again. Validate/probe reports are replaceable checks.
    results = json.loads(report.read_text(encoding='utf-8')) if action == 'Upload' and report and report.exists() else []
    if not isinstance(results, list):
        raise ValueError('Invalid upload receipt file.')

    def save_report():
        if not report:
            return
        temporary = None
        try:
            with tempfile.NamedTemporaryFile(mode='w', encoding='utf-8', dir=report.parent, delete=False) as stream:
                temporary = Path(stream.name)
                json.dump(results, stream, indent=2)
                stream.write('\n')
                stream.flush()
                os.fsync(stream.fileno())
            os.replace(temporary, report)
        finally:
            if temporary and temporary.exists():
                temporary.unlink()

    tasks = [None] if action == 'Probe' else packages
    failed = False
    try:
        for package in tasks:
            if action == 'Upload' and any(result.get('action') == 'Upload' and result.get('exitCode') == 0
                                         and result.get('account', '').casefold() == account.casefold()
                                         and result.get('sha256') == package['sha256']
                                         and result.get('file') == Path(package['path']).name for result in results):
                print(json.dumps({'action': action, 'file': Path(package['path']).name, 'status': 'already_uploaded'}), flush=True)
                continue
            if action == 'Probe':
                arguments = ['--list-providers']
            elif action == 'Validate':
                arguments = ['--validate-app', package['path']]
            else:
                arguments = ['--upload-app', '-f', package['path']]
            arguments += ['--username', account, '--password', '@env:OSM_APPLE_UPLOAD_PASSWORD']
            if request.get('providerPublicId'):
                arguments += ['--provider-public-id', request['providerPublicId']]
            print(json.dumps({'action': action, 'file': Path(package['path']).name if package else None, 'status': 'started'}), flush=True)
            completed = subprocess.run(['/usr/bin/xcrun', 'altool', *arguments],
                                       env=environment, input='', text=True,
                                       stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                                       timeout=1800)
            # Only the scrubbed output may leave this process or enter a report.
            output = completed.stdout.replace(secret, '[REDACTED]').replace(quote(secret, safe=''), '[REDACTED]')
            result = {'action': action, 'account': account, 'file': Path(package['path']).name if package else None,
                      'sha256': package['sha256'] if package else None,
                      'exitCode': completed.returncode, 'output': output}
            results.append(result)
            save_report()
            print(output[-12000:], flush=True)
            print(json.dumps({key: value for key, value in result.items() if key != 'output'}), flush=True)
            if completed.returncode:
                failed = True
                break
        return 1 if failed else 0
    finally:
        environment.pop('OSM_APPLE_UPLOAD_PASSWORD', None)
        secret = None


if __name__ == '__main__':
    try:
        sys.exit(run(json.load(sys.stdin)))
    except Exception as error:
        # Do not echo a malformed request or a subprocess environment.
        print(json.dumps({'status': 'failed', 'errorType': type(error).__name__}), flush=True)
        sys.exit(1)
