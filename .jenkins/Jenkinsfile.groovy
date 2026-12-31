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
                // Both branches must use the signer of main #19 until shared credentials are available.
                label 'unity && Garl'
            }
            steps {
                script {
                    def unityConfig = readProperties file: '.jenkins/unityProject.properties'
                    if (env.BRANCH_NAME in ['main', 'develop']) {
                        def manifest = 'Packages/net.slothsoft.snow-globe/Runtime/Plugins/Android/SnowGlobe.androidlib/src/main/AndroidManifest.xml'
                        def source = readFile(file: manifest)
                        def stamped = source.replace('android:value="main/0"', "android:value=\"${env.BRANCH_NAME}/${env.BUILD_NUMBER}\"")
                        if (source == stamped) {
                            error 'Missing SnowGlobe build marker'
                        }
                        writeFile file: manifest, text: stamped
                        env.PUBLISH_ANDROID = unityConfig.BUILD_FOR_ANDROID
                    }
                    unityProject(unityConfig)
                }
            }
        }

        stage('Publish Android APK') {
            when {
                beforeAgent true
                environment name: 'PUBLISH_ANDROID', value: '1'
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
            steps {
                unarchive mapping: ['build-android.apk': 'build-android.apk']
                sh 'rclone copyto --checksum --immutable build-android.apk "/data/builds/$PROJECT_NAME/$BRANCH_NAME/$BUILD_NUMBER.apk"'
            }
        }
    }
}
