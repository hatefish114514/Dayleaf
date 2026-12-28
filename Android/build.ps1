$ErrorActionPreference='Stop'
$env:JAVA_HOME='E:\app\android-studio\jbr'
$env:Path="$env:JAVA_HOME\bin;E:\app\Kotlin\kotlinc\bin;$env:Path"
$sdk='E:\app\Android\Sdk'
$jar="$sdk\platforms\android-36\android.jar"
$bt="$sdk\build-tools\36.0.0"
Set-Location $PSScriptRoot
$out=Join-Path $PSScriptRoot '..\daybuild'
New-Item -ItemType Directory -Force $out|Out-Null
function Check-Step {if($LASTEXITCODE){throw "Build failed $LASTEXITCODE"}}
kotlinc src\Main.kt src\Ical.kt -classpath $jar -jvm-target 1.8 -d "$out\app.jar"
Check-Step
& "$bt\aapt2.exe" compile --dir res -o "$out\res.zip"
Check-Step
& "$bt\aapt2.exe" link -A assets -I $jar --manifest AndroidManifest.xml -o "$out\unsigned.apk" "$out\res.zip"
Check-Step
Set-Location $out
& "$sdk\cmdline-tools\latest\bin\d8.bat" --min-api 26 --lib $jar app.jar 'E:\app\Kotlin\kotlinc\lib\kotlin-stdlib.jar'
Check-Step
jar uf unsigned.apk classes.dex
Check-Step
& "$bt\zipalign.exe" -f 4 unsigned.apk aligned.apk
Check-Step
if(!(Test-Path leaf-debug.jks)){
 keytool -genkeypair -keystore leaf-debug.jks -storepass android -keypass android -alias leaf -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Dayleaf Debug"
 Check-Step
}
& "$bt\apksigner.bat" sign --ks leaf-debug.jks --ks-pass pass:android --out Dayleaf.apk aligned.apk
Check-Step
& "$bt\apksigner.bat" verify --verbose Dayleaf.apk
Check-Step
