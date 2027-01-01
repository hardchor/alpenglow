"""Package an Apple Silicon player and sign both archive and update feed."""
from pathlib import Path
import argparse, base64, hashlib, os, plistlib, subprocess, tempfile
import xml.etree.ElementTree as ET

ACCOUNT = 'io.github.hardchor.alpenglow.beta'
REPO = 'hardchor/alpenglow'
SDK_HASH = '34940e60a4f8a0b1c3bcbb8a6ecc15a0708b55d0b667e9a3bfc732df354bb89e'
HERE = Path(__file__).resolve().parent

def run(*args):
    return subprocess.check_output(args, text=True).strip()

def package(player, destination, archive, smoke, old, prepare_only):
    if hashlib.sha256(archive.read_bytes()).hexdigest() != SDK_HASH:
        raise SystemExit('Expected the official Sparkle 2.11.0 tar.xz')
    if old and not smoke:
        raise SystemExit('An older fixture requires an isolated smoke test')
    destination.mkdir(parents=True, exist_ok=False)
    sdk = Path(tempfile.mkdtemp(dir=destination))
    try:
        run('tar','-xf', archive,'-C',sdk)
        keytool = sdk/'bin/generate_keys'
        signer = sdk/'bin/sign_update'
        if smoke:
            public = (smoke/'smoke.pub').read_text().strip()
            key = ['-f', smoke/'smoke.key']
            identifier = ACCOUNT+'.smoke'
            feed = 'http://127.0.0.1:48926/appcast.xml'
        else:
            public = run(keytool, '--account', ACCOUNT, '-p')
            key = ['--account', ACCOUNT]
            identifier = ACCOUNT
            feed = f'https://raw.githubusercontent.com/{REPO}/main/Updates/appcast.xml'
        if len(base64.b64decode(public, validate=True)) != 32:
            raise ValueError('Invalid public key')
        app = destination/'Alpenglow Season.app'
        run('ditto', player, app)
        contents = app/'Contents'
        info = contents/'Info.plist'
        settings = plistlib.loads(info.read_bytes())
        if settings['CFBundleIdentifier'] != ACCOUNT or int(settings['CFBundleVersion']) <= 1:
            raise ValueError('Unexpected bundle identifier or build number')
        if run('lipo','-archs',contents/'MacOS'/settings['CFBundleExecutable'])!='arm64':
            raise ValueError('Expected Apple Silicon')
        if old:
            settings.update(CFBundleShortVersionString='0.70.99', CFBundleVersion='7099')
        settings.update(CFBundleIdentifier=identifier, SUFeedURL=feed,
                        SUPublicEDKey=public, SUVerifyUpdateBeforeExtraction=True,
                        SURequireSignedFeed=True, SURequireFeedBundleIdentifier=True,
                        SUEnableSystemProfiling=False, SUEnableJavaScript=False)
        if smoke:
            settings.update(SUEnableAutomaticChecks=False,
                            NSAppTransportSecurity={'NSAllowsLocalNetworking':True})
        info.write_bytes(plistlib.dumps(settings))
        framework = contents/'Frameworks/Sparkle.framework'
        run('ditto',sdk/'Sparkle.framework',framework)
        run('ditto',sdk/'LICENSE',contents/'Resources/Sparkle-LICENSE.txt')
        plugin = contents/'PlugIns/libAlpenglowUpdates.dylib'
        run('xcrun','clang','-isysroot',os.environ.get('SDKROOT') or run('xcrun','--show-sdk-path'),
            '-dynamiclib','-arch','arm64','-mmacosx-version-min=12.0','-fobjc-arc',
            '-framework','Cocoa','-F'+str(sdk),'-framework','Sparkle',
            '-Wl,-rpath,@loader_path/../Frameworks','-install_name','@rpath/'+plugin.name,
            HERE/'Updates.m','-o',plugin)
        # Cheetah records compiler paths in local symbols and temporary install names.
        purr = contents/'Resources/Data/StreamingAssets/Purr'
        for library in sorted(purr.glob('*.dylib')):
            run('xcrun','strip','-S','-x',library)
            run('xcrun','install_name_tool','-id','@rpath/'+library.name,library)
            run('codesign','--force','--sign','-',library)
            run('codesign','--verify','--all-architectures','--strict',library)
            data = library.read_bytes().lower()
            if b'/users/' in data or b'/private/tmp/' in data:
                raise ValueError('Local paths remain in '+library.name)
        for obj in [plugin, app]:
            run('codesign','--force','--sign','-',obj)
        run('codesign','--verify','--deep','--strict',app)
        if old:
            return
        version = settings['CFBundleShortVersionString']
        build = settings['CFBundleVersion']
        tag = f'v{version}-beta.{build}'
        filename = f'Alpenglow-{version}-{build}-arm64.zip'
        output = destination/filename
        url = ('http://127.0.0.1:48926/' if smoke else
               f'https://github.com/{REPO}/releases/download/{tag}/') + filename
        run('ditto','-c','-k','--keepParent','--norsrc',app,output)
        if output.stat().st_size >= 2**31:
            raise ValueError('Archive exceeds GitHub release limit')
        print(run('shasum','-a','256',output),flush=True)
        if prepare_only:
            print("Local candidate only. No signed release feed created.")
            return
        sign_release(signer, key, output, settings, url, tag)
    finally:
        import shutil
        shutil.rmtree(sdk)

def sign_release(signer, key, output, settings, url, tag):
    identifier = settings['CFBundleIdentifier']
    version = settings['CFBundleShortVersionString']
    build = settings['CFBundleVersion']
    signature = run(signer,*key,'-p',output)
    run(signer,*key,'--verify',output,signature)
    root = ET.Element('rss',{'version':'2.0','xmlns:sparkle':'http://www.andymatuschak.org/xml-namespaces/sparkle'})
    channel = ET.SubElement(root,'channel')
    ET.SubElement(channel,'title').text = 'Alpenglow · Mac beta'
    ET.SubElement(channel,'sparkle:bundleIdentifier').text = identifier
    item = ET.SubElement(channel,'item')
    ET.SubElement(item,'title').text = f'Alpenglow {version} · Beta {build}'
    ET.SubElement(item,'sparkle:version').text = build
    ET.SubElement(item,'sparkle:shortVersionString').text = version
    ET.SubElement(item,'sparkle:minimumSystemVersion').text = settings['LSMinimumSystemVersion']
    ET.SubElement(item,'enclosure',{'url':url,'length':str(output.stat().st_size),
        'type':'application/octet-stream','sparkle:edSignature':signature})
    xml = output.parent/'appcast.xml'
    ET.indent(root)
    ET.ElementTree(root).write(xml, encoding='utf-8', xml_declaration=True)
    run(signer,*key,xml)
    run(signer,*key,'--verify',xml)
    print('Verified signed archive and feed for',tag)


def sign_candidate(output, expected_hash, archive):
    """Sign the exact ZIP that passed review, with the key embedded in its app."""
    import zipfile
    if hashlib.sha256(archive.read_bytes()).hexdigest() != SDK_HASH:
        raise ValueError('Wrong Sparkle SDK')
    if hashlib.sha256(output.read_bytes()).hexdigest() != expected_hash:
        raise ValueError('Candidate changed since review')
    with zipfile.ZipFile(output) as bundle:
        settings = plistlib.loads(bundle.read('Alpenglow Season.app/Contents/Info.plist'))
    version = settings['CFBundleShortVersionString']
    build = settings['CFBundleVersion']
    if (settings['CFBundleIdentifier'] != ACCOUNT or
        settings['SUFeedURL'] != f'https://raw.githubusercontent.com/{REPO}/main/Updates/appcast.xml' or
        output.name != f'Alpenglow-{version}-{build}-arm64.zip'):
        raise ValueError('Wrong release candidate')
    tag = f'v{version}-beta.{build}'
    url = f'https://github.com/{REPO}/releases/download/{tag}/{output.name}'
    with tempfile.TemporaryDirectory() as work:
        sdk = Path(work)
        run('tar','-xf',archive,'-C',sdk)
        key = ['--account',ACCOUNT]
        if run(sdk/'bin/generate_keys',*key,'-p') != settings['SUPublicEDKey']:
            raise ValueError('Wrong signing key')
        sign_release(sdk/'bin/sign_update',key,output,settings,url,tag)

if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('player',type=Path)
    parser.add_argument('destination',type=Path)
    parser.add_argument('archive',type=Path)
    parser.add_argument('--smoke',type=Path,help='Isolated folder with disposable key pair')
    parser.add_argument('--prepare-only',action='store_true',help='Stage an archive without using a private key')
    parser.add_argument('--old',action='store_true',help='Prepare the lower build number fixture')
    parser.add_argument('--sign-reviewed',metavar='SHA256',
                        help='Use player as an existing ZIP in destination and sign it without rebuilding')
    args = vars(parser.parse_args())
    digest = args.pop('sign_reviewed')
    if digest:
        if args['player'].resolve().parent != args['destination'].resolve() or any(
                args[k] for k in ('smoke','old','prepare_only')):
            parser.error('Pass the reviewed ZIP, its directory and the SDK archive only')
        sign_candidate(args['player'],digest,args['archive'])
    else:
        package(**args)
