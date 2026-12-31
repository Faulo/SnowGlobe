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
                label 'unity'
            }
            steps {
                script {
                    def unityConfig = readProperties file: '.jenkins/unityProject.properties'
                    unityProject(unityConfig)
                    env.PUBLISH_ANDROID = unityConfig.BUILD_FOR_ANDROID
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
