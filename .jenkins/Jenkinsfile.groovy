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
                anyOf {
                    branch pattern: 'main', comparator: 'EQUALS'
                    branch pattern: 'develop', comparator: 'EQUALS'
                }
                environment name: 'PUBLISH_ANDROID', value: '1'
                expression { currentBuild.currentResult == 'SUCCESS' }
            }
            agent {
                label 'Mörkö'
            }
            options {
                skipDefaultCheckout()
            }
            steps {
                dir("${env.WORKSPACE_TMP}/publish-android") {
                    unarchive mapping: ['build-android.apk': 'build-android.apk']
                    sh '''
                        set -eu
                        test -s build-android.apk
                        digest=$(sha256sum build-android.apk)
                        # The default socket on Mörkö belongs to groke.
                        docker --context default run --rm -i --network none --read-only \\
                            --mount type=volume,source=daniel-schulz_farah-data,target=/builds,volume-subpath=builds/SnowGlobe \\
                            alpine@sha256:28bd5fe8b56d1bd048e5babf5b10710ebe0bae67db86916198a6eec434943f8b \\
                            sh -eu -c '
                                dir=/builds/$1
                                mkdir -p "$dir"
                                tmp=$(mktemp "$dir/.upload.XXXXXX")
                                trap "rm -f -- $tmp" EXIT
                                cat > "$tmp"
                                echo "$3  $tmp" | sha256sum -c -
                                chmod 644 "$tmp"
                                # Publish atomically and refuse to overwrite a reused build number.
                                ln "$tmp" "$dir/$2.apk"
                            ' publish "$BRANCH_NAME" "$BUILD_NUMBER" "${digest%% *}" < build-android.apk
                    '''
                }
            }
            post {
                always {
                    dir("${env.WORKSPACE_TMP}/publish-android") {
                        deleteDir()
                    }
                }
            }
        }
    }
}
