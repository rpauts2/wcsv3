#!/bin/bash 
# War3ft Complete RPG Platform - Linux Deployment 
echo "Deploying War3ft RPG Platform to CS2 server..." 
if [ -d "content" ]; then cp -r content ../cs2/addons/counterstrikesharp/plugins/; fi 
echo "War3ft RPG Platform deployed successfully!" 
