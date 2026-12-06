const { X509Certificate } = require('node:crypto');
const { mkdir, readFile, rm, writeFile } = require('node:fs/promises');
const path = require('node:path');
const { withAndroidManifest, withDangerousMod } = require('expo/config-plugins');

const usbConfig = '@xml/hrm_usb_network_security';

function loopbackOrigin(value) {
  const url = URL.parse(value ?? '');
  if (!url || url.protocol !== 'https:' || url.hostname !== '127.0.0.1' ||
      url.username || url.password || url.pathname !== '/' || url.search || url.hash) {
    throw new Error('The Android USB build requires an HTTPS origin on 127.0.0.1.');
  }
  return url.origin;
}

async function readLoopbackCa(file) {
  const pem = (await readFile(file, 'utf8')).trim();
  if (!/^-----BEGIN CERTIFICATE-----\r?\n[A-Za-z0-9+/=\r\n]+\r?\n-----END CERTIFICATE-----$/.test(pem)) {
    throw new Error('The Android USB build requires one public CA certificate in PEM format.');
  }
  const cert = new X509Certificate(pem);
  const now = Date.now();
  if (!cert.ca || now < Date.parse(cert.validFrom) || now >= Date.parse(cert.validTo)) {
    throw new Error('The Android USB CA must be a currently valid CA certificate.');
  }
  return cert.raw;
}

module.exports = function withHrmNetworkSecurity(config) {
  const caFile = process.env.HRM_ANDROID_LOOPBACK_CA;
  if (caFile) {
    const apiOrigin = loopbackOrigin(process.env.EXPO_PUBLIC_API_URL);
    const webOrigin = loopbackOrigin(process.env.EXPO_PUBLIC_HRM_WEB_URL ?? apiOrigin);
    if (apiOrigin !== webOrigin) throw new Error('Android USB requires the API and web on the same origin.');
  }
  config = withAndroidManifest(config, (mod) => {
    const application = mod.modResults.manifest.application[0];
    application.$['android:usesCleartextTraffic'] = 'false';
    if (caFile) application.$['android:networkSecurityConfig'] = usbConfig;
    else if (application.$['android:networkSecurityConfig'] === usbConfig) {
      delete application.$['android:networkSecurityConfig'];
    }
    return mod;
  });
  return withDangerousMod(config, ['android', async (mod) => {
    const resources = path.join(mod.modRequest.platformProjectRoot, 'app', 'src', 'main', 'res');
    const certificate = path.join(resources, 'raw', 'hrm_usb_ca.cer');
    const networkConfig = path.join(resources, 'xml', 'hrm_usb_network_security.xml');
    if (caFile) {
      const publicCa = await readLoopbackCa(path.resolve(mod.modRequest.projectRoot, caFile));
      await mkdir(path.dirname(certificate), { recursive: true });
      await mkdir(path.dirname(networkConfig), { recursive: true });
      await writeFile(certificate, publicCa);
      await writeFile(networkConfig, `<?xml version="1.0" encoding="utf-8"?>
<network-security-config>
    <base-config cleartextTrafficPermitted="false" />
    <domain-config cleartextTrafficPermitted="false">
        <domain includeSubdomains="false">127.0.0.1</domain>
        <trust-anchors>
            <certificates src="@raw/hrm_usb_ca" />
        </trust-anchors>
    </domain-config>
</network-security-config>
`);
    } else {
      await rm(certificate, { force: true });
      await rm(networkConfig, { force: true });
    }
    return mod;
  }]);
};
