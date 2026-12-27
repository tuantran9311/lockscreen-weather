# Security

Please report security problems privately: on the **Security** tab of this repository, choose **Report a vulnerability**. Do not open a public issue.

Include the app version, what happens and how to reproduce it. This is a volunteer project, so an answer may take some days. Only the newest release receives fixes.

## Check a download

- Get the app only from the Releases page of this repository.
- Compare the SHA-256 of the installer with the one on the release page.
- The signing certificate has the thumbprint `5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80`. If the installer shows a different one, stop. Changes of certificate are announced on the release page.

## Remove the certificate by hand

Uninstalling normally removes it. If it is still there, run this in a terminal opened as administrator:

```
certutil -delstore TrustedPeople 5608A0E248FAD7716CFA237E48EDBDDE8E2C0E80
```
