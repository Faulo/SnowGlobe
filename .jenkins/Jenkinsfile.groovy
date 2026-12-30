pipeline {
    agent {
        label 'unity'
    }

    options {
        disableConcurrentBuilds()
        disableResume()
        disableRestartFromStage()
    }

    stages {
        stage('Read unityProject.properties') {
            steps {
                script {
                    def unityConfig = readProperties file: '.jenkins/unityProject.properties'

					withUnity {
						unityProject(unityConfig)
					}
                }
            }
        }
    }
}