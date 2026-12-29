# Maintainer: kane250
pkgname=violettoolbox-linux
pkgver=1.0.0
pkgrel=1
pkgdesc="紫罗兰工具箱 Linux 移植版 - Android 搞机工具箱 (Avalonia 跨平台)"
arch=('x86_64')
url="https://github.com/kane250/VioletToolbox-Linux"
license=('GPL-3.0')
depends=('adb' 'fastboot' 'scrcpy' 'aria2')
source=("${pkgname}-${pkgver}.tar.gz::https://github.com/kane250/VioletToolbox-Linux/archive/refs/heads/master.tar.gz")
sha256sums=('SKIP')

build() {
  cd "${srcdir}/VioletToolbox-Linux"
  dotnet publish VioletToolBox.Linux/VioletToolBox.Linux.csproj \
    -c Release -r linux-x64 --self-contained true -o publish
}

package() {
  cd "${srcdir}/VioletToolbox-Linux"
  install -Dm755 publish/VioletToolBox.Linux "${pkgdir}/usr/bin/violettoolbox"
  install -Dm644 VioletToolBox.desktop "${pkgdir}/usr/share/applications/violettoolbox.desktop"
  install -Dm644 "${srcdir}/violettoolbox.png" "${pkgdir}/usr/share/icons/hicolor/128x128/apps/violettoolbox.png"
}
