pipeline {
    agent none

    options {
        disableConcurrentBuilds()
        disableResume()
        disableRestartFromStage()
    }

    stages {
        stage('Build Unity project') {
            agent {
                label 'unity && linux'
            }
            steps {
                script {
                    def profile = env.BRANCH_NAME == 'main' ? 'main' : 'develop'
                    def unityConfig = readProperties file: ".jenkins/unityProject.${profile}.properties"
                    if (env.BRANCH_NAME in ['main', 'develop']) {
                        def manifest = 'Packages/net.slothsoft.snow-globe/Runtime/Plugins/Android/SnowGlobe.androidlib/src/main/AndroidManifest.xml'
                        def source = readFile(file: manifest)
                        def stamped = source.replace('android:value="main/0"', "android:value=\"${env.BRANCH_NAME}/${env.BUILD_NUMBER}\"")
                        if (source == stamped) {
                            error 'Missing SnowGlobe build marker'
                        }
                        writeFile file: manifest, text: stamped
                        // Reserve build-android.apk for the verified, signed artifact.
                        unityConfig.BUILD_NAME = 'intermediate'
                        env.PUBLISH_ANDROID = unityConfig.BUILD_FOR_ANDROID
                        env.PUBLISH_WEBGL = unityConfig.BUILD_FOR_WEBGL
                    }
                    unityProject(unityConfig)
                    if (env.PUBLISH_ANDROID == '1' && currentBuild.currentResult == 'SUCCESS') {
                        stage('Sign Android APK') {
                            signAndroidApk()
                        }
                    }
                }
            }
        }

        stage('Publish builds') {
            when {
                beforeAgent true
                anyOf {
                    environment name: 'PUBLISH_ANDROID', value: '1'
                    environment name: 'PUBLISH_WEBGL', value: '1'
                }
                expression { currentBuild.currentResult == 'SUCCESS' }
            }
            agent {
                docker {
                    label 'Mörkö'
                    image 'rclone/rclone'
                    args '--entrypoint= -v daniel-schulz_farah-data:/data'
                }
            }
            options {
                skipDefaultCheckout()
            }
            environment {
                PROJECT_NAME = "${env.JOB_NAME.split('/')[-2]}"
            }
            stages {
                stage('Publish Android APK') {
                    when {
                        environment name: 'PUBLISH_ANDROID', value: '1'
                    }
                    steps {
                        unarchive mapping: ['build-android.apk': 'build-android.apk']
                        sh 'rclone copyto --checksum --immutable build-android.apk "/data/builds/$PROJECT_NAME/$BRANCH_NAME/$BUILD_NUMBER.apk"'
                    }
                }
                stage('Publish WebGL') {
                    when {
                        environment name: 'PUBLISH_WEBGL', value: '1'
                    }
                    steps {
                        unarchive mapping: ['intermediate-webgl.zip': 'intermediate-webgl.zip']
                        dir('webgl') {
                            deleteDir()
                        }
                        unzip zipFile: 'intermediate-webgl.zip', dir: 'webgl'
                        sh 'rclone sync --checksum webgl "/data/builds/$PROJECT_NAME/$BRANCH_NAME/html"'
                    }
                }
            }
        }
    }
}

def signAndroidApk() {
    def version = readProperties(file: 'ProjectSettings/ProjectVersion.txt').m_EditorVersion
    dir("${env.WORKSPACE_TMP}/signing") {
        deleteDir()
        unarchive mapping: ['intermediate-android.apk': 'intermediate-android.apk']
        withCredentials([certificate(credentialsId: 'Slothsoft-SnowGlobe-Android',
                keystoreVariable: 'ANDROID_KEYSTORE', passwordVariable: 'ANDROID_PASSWORD')]) {
            withEnv(["EDITOR_VERSION=${version}", 'JENKINS_UNITY_ENV=EDITOR_VERSION:ANDROID_KEYSTORE:ANDROID_PASSWORD']) {
                withUnity {
                    exec(script: '''
                        set -eu
                        android="$HOME/Unity/Hub/Editor/$EDITOR_VERSION/Editor/Data/PlaybackEngines/AndroidPlayer"
                        signer=$(find "$android/SDK/build-tools" -name apksigner.jar | sort -V | tail -1)
                        java="$android/OpenJDK/bin/java"
                        "$java" -jar "$signer" sign --ks "$ANDROID_KEYSTORE" --ks-type PKCS12 \\
                            --ks-key-alias snowglobe --ks-pass env:ANDROID_PASSWORD \\
                            --out build-android.apk intermediate-android.apk
                        report=$("$java" -jar "$signer" verify --verbose --print-certs build-android.apk)
                        echo "$report"
                        echo "$report" | grep -Fxq 'Number of signers: 1'
                        echo "$report" | grep -Fxq 'Signer #1 certificate SHA-256 digest: b7ec050389651df1aeb7df38677168e9e3cef2cac4582fd62b76feea6dd922f7'
                    ''')
                }
            }
        }
        archiveArtifacts artifacts: 'build-android.apk'
    }
}
