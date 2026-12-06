const { withDangerousMod, withMainApplication } = require('expo/config-plugins');
const { mkdir, readFile, writeFile } = require('node:fs/promises');
const path = require('node:path');

module.exports = function withHrmCsvDocument(config) {
  config = withMainApplication(config, mod => {
    const registration = 'packages.add(HrmCsvDocumentPackage())';
    const packages = 'val packages = PackageList(this).packages';
    const { contents } = mod.modResults;
    if (!contents.includes(registration)) {
      if (!contents.includes(packages)) throw new Error('Unable to register the HRM CSV document package.');
      mod.modResults.contents = contents.replace(packages, packages + '\n            ' + registration);
    }
    return mod;
  });
  return withDangerousMod(config, ['android', async mod => {
    const applicationId = mod.android.package;
    const directory = path.join(mod.modRequest.platformProjectRoot, 'app', 'src', 'main', 'java', ...applicationId.split('.'));
    const source = await readFile(path.join(__dirname, 'android', 'HrmCsvDocumentPackage.kt'), 'utf8');
    await mkdir(directory, { recursive: true });
    await writeFile(path.join(directory, 'HrmCsvDocumentPackage.kt'), source.replace('__HRM_ANDROID_PACKAGE__', applicationId));
    return mod;
  }]);
};
