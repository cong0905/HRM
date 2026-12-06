const { withDangerousMod } = require('expo/config-plugins');
const { copyFile, mkdir } = require('node:fs/promises');
const path = require('node:path');

module.exports = function withHrmAndroidIcons(config) {
  return withDangerousMod(config, ['android', async (mod) => {
    const { projectRoot, platformProjectRoot } = mod.modRequest;
    const font = require.resolve(
      '@expo/vector-icons/build/vendor/react-native-vector-icons/Fonts/Ionicons.ttf',
      { paths: [projectRoot] }
    );
    const fontsDirectory = path.join(platformProjectRoot, 'app', 'src', 'main', 'assets', 'fonts');
    await mkdir(fontsDirectory, { recursive: true });
    // React Native resolves this filename using the case-sensitive family name registered by Ionicons.
    await copyFile(font, path.join(fontsDirectory, 'ionicons.ttf'));
    return mod;
  }]);
};
